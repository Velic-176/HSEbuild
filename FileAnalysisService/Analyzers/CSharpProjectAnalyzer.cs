using System.IO.Compression;
using FileAnalysisService.Entities;

using System.Xml;
using System.Xml.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FileAnalysisService.Analyzers;

public class CSharpProjectAnalyzer : IProjectAnalyzer
{
    private const long MaxArchiveSize = 50L * 1024 * 1024; // размер архива <=50мб
    private const long MaxUncompressedSize = 200L * 1024 * 1024; // размер распакованных файлов <=200мб
    private const int MaxEntries = 10_000; // кол-во записей в архиве <= 10'000

    private static readonly HashSet<string> SupportedFrameworks = new() {
        "net5.0", "net6.0", "net7.0", "net8.0", "net9.0", "net10.0"};

    private static readonly string[] CheckNames = {
    "ArchiveValid", "ProjectFileExists", "ProjectFileValid", "SourceFilesExist",
    "TargetFrameworkValid", "ProjectReferencesValid", "SourceSyntaxValid", "EntryPointExists"};

    private static AnalysisResult CompleteAnalysis(AnalysisResult result)
    {
        var completedChecks = result.Checks
            .Select(check => check.Name)
            .ToHashSet();

        // добавление результатов невыполненных проверок
        foreach (string name in CheckNames)
        {
            if (completedChecks.Contains(name))
                continue;

            result.Checks.Add(new CheckResult
            {
                Name = name,
                Status = CheckStatus.Skipped,
                Details = "Prerequisite checks failed"
            });
        }

        // определение итогового результата анализа
        result.IsBuildable = result.Checks.All(
            check => check.Status == CheckStatus.Passed);

        return result;
    }

    public async Task<AnalysisResult> AnalyzeAsync(
        Stream content,
        CancellationToken cancellationToken = default)
    {
        if (!content.CanRead || !content.CanSeek || content.Position != 0)
            throw new ArgumentException(
                "Content must be readable, seekable and positioned at the beginning",
                nameof(content));

        var result = new AnalysisResult();

        if (content.Length > MaxArchiveSize)
        {
            result.Checks.Add(new CheckResult
            {
                Name = "ArchiveValid",
                Status = CheckStatus.Failed,
                Details = "Archive size exceeds the limit"
            });

            return CompleteAnalysis(result);
        }

        try
        {   // чек архива ()
            using var archive = new ZipArchive(
                content, ZipArchiveMode.Read, leaveOpen: true);

            var archiveCheck = await CheckArchiveAsync(archive, cancellationToken);

            result.Checks.Add(archiveCheck);

            if (archiveCheck.Status != CheckStatus.Passed)
                return CompleteAnalysis(result);

            // поиск .proj файлов
            var projectFiles = FindProjectFiles(archive);

            // проверка на количество .proj файлов
            var existsCheck = CheckProjectFileExists(projectFiles);
            result.Checks.Add(existsCheck);

            if (existsCheck.Status != CheckStatus.Passed)
                return CompleteAnalysis(result);

            // [метаданные файлов : распарс XML]
            var projects = new Dictionary<ZipArchiveEntry, XDocument>();

            // проверка .proj: синтаксическая корректность, корневой тег = Project
            var validCheck = await CheckProjectFileValidAsync(
                projectFiles, projects, cancellationToken);

            result.Checks.Add(validCheck);

            if (validCheck.Status != CheckStatus.Passed)
                return CompleteAnalysis(result);

            // поиск .cs файлов относительно .proj файлов
            var sources = FindSourceFiles(archive, projectFiles);

            var sourcesCheck = CheckSourceFilesExist(sources);
            result.Checks.Add(sourcesCheck);

            // проверка на поддерживаемые фреймворки
            var frameworkCheck = CheckTargetFrameworkValid(projects);
            result.Checks.Add(frameworkCheck);

            // проверка на внутренние зависимости 
            var referencesCheck = CheckProjectReferencesValid(projects);
            result.Checks.Add(referencesCheck);

            var syntaxTrees = await ParseSourceFilesAsync(sources, cancellationToken);

            // синтаксическая проверка кода
            var syntaxCheck = CheckSourceSyntaxValid(syntaxTrees, cancellationToken);

            result.Checks.Add(syntaxCheck);

            // проверка точек входа
            var entryPointCheck = CheckEntryPointExists(projects, sources, syntaxTrees);

            result.Checks.Add(entryPointCheck);
        }
        catch (InvalidDataException)
        {
            // проверка на успешную проверку архива
            var archiveCheck = result.Checks.FirstOrDefault(check => check.Name == "ArchiveValid");

            if (archiveCheck == null)
            {
                result.Checks.Add(new CheckResult
                {
                    Name = "ArchiveValid",
                    Status = CheckStatus.Failed,
                    Details = "Invalid ZIP archive"
                });
            }
            else
            {
                archiveCheck.Status = CheckStatus.Failed;
                archiveCheck.Details = "Invalid ZIP archive";
            }
        }

        return CompleteAnalysis(result);
    }

    private async Task<CheckResult> CheckArchiveAsync(ZipArchive archive, CancellationToken cancellationToken)
    {
        var result = new CheckResult
        {
            Name = "ArchiveValid",
            Status = CheckStatus.Failed
        };

        if (archive.Entries.Count > MaxEntries)
        {
            result.Details = "Too many archive entries";
            return result;
        }

        long totalSize = 0;
        int fileCount = 0;
        var buffer = new byte[81920];
        var paths = new HashSet<string>(StringComparer.Ordinal);

        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? path = NormalizePath(entry.FullName);

            if (path == null || (path.Length == 0 && !string.IsNullOrEmpty(entry.Name)))
            {
                result.Details = $"Invalid archive entry path: {entry.FullName}";
                return result;
            }

            if (!paths.Add(path))
            {
                result.Details = $"Duplicate archive entry path: {entry.FullName}";
                return result;
            }

            if (!string.IsNullOrEmpty(entry.Name))
                fileCount++;

            if (entry.Length > MaxUncompressedSize - totalSize)
            {
                result.Details = "Uncompressed size exceeds the limit";
                return result;
            }

            using var stream = entry.Open();

            long entrySize = 0;
            int bytesRead;

            while ((bytesRead = await stream.ReadAsync(
                buffer.AsMemory(), cancellationToken)) > 0)
            {
                entrySize += bytesRead;
                totalSize += bytesRead;

                if (totalSize > MaxUncompressedSize)
                {
                    result.Details = "Uncompressed size exceeds the limit";
                    return result;
                }
            }

            if (entrySize != entry.Length)
            {
                result.Details = "Invalid archive entry size";
                return result;
            }
        }

        if (fileCount == 0 || totalSize == 0)
        {
            result.Details = "Archive contains no non-empty files";
            return result;
        }

        result.Status = CheckStatus.Passed;
        result.Details = "Archive is valid";

        return result;
    }

    private static List<ZipArchiveEntry> FindProjectFiles(ZipArchive archive)
    {
        return archive.Entries.Where(entry =>
            entry.Name.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static CheckResult CheckProjectFileExists(List<ZipArchiveEntry> projectFiles)
    {
        bool exists = projectFiles.Count > 0;

        return new CheckResult
        {
            Name = "ProjectFileExists",
            Status = exists ? CheckStatus.Passed : CheckStatus.Failed,
            Details = exists ? $"Found {projectFiles.Count} project file(s)" : "No .csproj files found"
        };
    }

    private static async Task<CheckResult> CheckProjectFileValidAsync(
        List<ZipArchiveEntry> projectFiles,
        Dictionary<ZipArchiveEntry, XDocument> projects,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        foreach (var file in projectFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var stream = file.Open();

                var document = await XDocument.LoadAsync(
                    stream,
                    LoadOptions.None,
                    cancellationToken);

                if (document.Root?.Name.LocalName != "Project")
                {
                    errors.Add($"{file.FullName}: invalid root element");
                    continue;
                }

                projects.Add(file, document);
            }
            catch (XmlException)
            {
                errors.Add($"{file.FullName}: invalid XML");
            }
        }

        return new CheckResult
        {
            Name = "ProjectFileValid",
            Status = errors.Count == 0 ? CheckStatus.Passed : CheckStatus.Failed,
            Details = errors.Count == 0 ? "All project files are valid" : string.Join("; ", errors)
        };
    }

    private static string? NormalizePath(string path)
    {
        path = path.Replace('\\', '/');

        if (string.IsNullOrWhiteSpace(path) || path.StartsWith('/') || path.Contains(':'))
            return null;

        var segments = new List<string>();

        foreach (string segment in path.Split('/'))
        {
            if (segment == "." || segment.Length == 0)
                continue;

            if (segment == "..")
            {
                if (segments.Count == 0)
                    return null;

                segments.RemoveAt(segments.Count - 1);
            }
            else
                segments.Add(segment);
        }

        return string.Join("/", segments);
    }

    private static string GetDirectory(string path)
    {
        int index = path.LastIndexOf('/');

        return index < 0
            ? string.Empty
            : path[..(index + 1)];
    }

    private static Dictionary<ZipArchiveEntry, List<ZipArchiveEntry>> FindSourceFiles(
        ZipArchive archive, List<ZipArchiveEntry> projectFiles)
    {
        var sources = projectFiles.ToDictionary(
            project => project,
            project => new List<ZipArchiveEntry>());

        var projectDirectories = projectFiles
            .Select(project => new
            {
                Project = project,
                Directory = GetDirectory(NormalizePath(project.FullName)!)
            })
            .OrderByDescending(project => project.Directory.Length)
            .ToList();

        // принадлежность исходника определяется по ближайшей родительской директории проекта
        foreach (var entry in archive.Entries)
        {
            string path = NormalizePath(entry.FullName)!;

            if (string.IsNullOrEmpty(entry.Name) || !path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                continue;

            var owner = projectDirectories.FirstOrDefault(project => path.StartsWith(
                project.Directory, StringComparison.Ordinal));

            if (owner == null)
                continue;

            string relativePath = path[owner.Directory.Length..];

            var directories = GetDirectory(relativePath).Split('/');

            if (directories.Any(directory =>
                directory.Equals("bin", StringComparison.OrdinalIgnoreCase) ||
                directory.Equals("obj", StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            // добавление ко всем .proj родительской директории
            foreach (var project in projectDirectories)
            {
                if (project.Directory == owner.Directory)
                    sources[project.Project].Add(entry);
            }
        }

        return sources;
    }

    private static CheckResult CheckSourceFilesExist(
        Dictionary<ZipArchiveEntry, List<ZipArchiveEntry>> sources)
    {
        var errors = new List<string>();

        foreach (var (project, files) in sources)
        {
            if (files.Count == 0)
                errors.Add($"{project.FullName}: no C# source files");
        }

        return new CheckResult
        {
            Name = "SourceFilesExist",
            Status = errors.Count == 0
                ? CheckStatus.Passed
                : CheckStatus.Failed,
            Details = errors.Count == 0
                ? "All projects contain C# source files"
                : string.Join("; ", errors)
        };
    }

    private static CheckResult CheckTargetFrameworkValid(
        Dictionary<ZipArchiveEntry, XDocument> projects)
    {
        var errors = new List<string>();

        foreach (var (file, document) in projects)
        {
            var properties = document.Root!
                .Elements()
                .Where(element => element.Name.LocalName == "PropertyGroup")
                .SelectMany(group => group.Elements())
                .ToList();

            if (properties.Any(element =>
                element.Name.LocalName == "TargetFrameworks"))
            {
                errors.Add($"{file.FullName}: multitargeting is not supported");
                continue;
            }

            var frameworks = properties
                .Where(element => element.Name.LocalName == "TargetFramework")
                .Select(element => element.Value.Trim())
                .ToList();

            if (frameworks.Count != 1)
            {
                errors.Add($"{file.FullName}: expected one TargetFramework");
                continue;
            }

            if (!SupportedFrameworks.Contains(frameworks[0]))
            {
                errors.Add($"{file.FullName}: unsupported framework {frameworks[0]}");
            }
        }

        return new CheckResult
        {
            Name = "TargetFrameworkValid",
            Status = errors.Count == 0
                ? CheckStatus.Passed
                : CheckStatus.Failed,
            Details = errors.Count == 0
                ? "All target frameworks are supported"
                : string.Join("; ", errors)
        };
    }

    // для нахождения абс (относительно архива) пути к файлу
    private static string? ResolveProjectPath(string projectPath, string referencePath)
    {
        referencePath = referencePath.Replace('\\', '/');

        if (string.IsNullOrWhiteSpace(referencePath) ||
            referencePath.StartsWith('/') || referencePath.Contains(':'))
        {
            return null;
        }

        return NormalizePath(GetDirectory(NormalizePath(projectPath)!) + referencePath);
    }

    private static CheckResult CheckProjectReferencesValid(
        Dictionary<ZipArchiveEntry, XDocument> projects)
    {
        var errors = new List<string>();

        var projectPaths = projects.Keys
            .Select(file => NormalizePath(file.FullName))
            .ToHashSet(StringComparer.Ordinal);

        foreach (var (file, document) in projects)
        {
            var references = document.Descendants()
                .Where(element => element.Name.LocalName == "ProjectReference");

            foreach (var reference in references)
            {
                string? include = reference.Attribute("Include")?.Value;

                if (string.IsNullOrWhiteSpace(include))
                {
                    errors.Add($"{file.FullName}: missing ProjectReference Include");
                    continue;
                }

                string? targetPath = ResolveProjectPath(file.FullName, include);

                if (targetPath == null)
                {
                    errors.Add($"{file.FullName}: invalid reference path {include}");
                    continue;
                }

                if (!projectPaths.Contains(targetPath))
                    errors.Add($"{file.FullName}: referenced project not found: {include}");
            }
        }

        return new CheckResult
        {
            Name = "ProjectReferencesValid",
            Status = errors.Count == 0
                ? CheckStatus.Passed
                : CheckStatus.Failed,
            Details = errors.Count == 0
                ? "All project references are valid"
                : string.Join("; ", errors)
        };
    }

    private static async Task<Dictionary<ZipArchiveEntry, SyntaxTree>>
    ParseSourceFilesAsync(
        Dictionary<ZipArchiveEntry, List<ZipArchiveEntry>> sources,
        CancellationToken cancellationToken)
    {
        var syntaxTrees = new Dictionary<ZipArchiveEntry, SyntaxTree>();

        foreach (var file in sources.Values.SelectMany(files => files).Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();

            using var stream = file.Open();
            using var reader = new StreamReader(stream);

            string content = await reader.ReadToEndAsync(cancellationToken);

            var tree = CSharpSyntaxTree.ParseText(
                content,
                path: file.FullName,
                cancellationToken: cancellationToken);

            syntaxTrees.Add(file, tree);
        }

        return syntaxTrees;
    }

    private static CheckResult CheckSourceSyntaxValid(
        Dictionary<ZipArchiveEntry, SyntaxTree> syntaxTrees,
        CancellationToken cancellationToken)
    {
        var errors = new List<string>();

        foreach (var tree in syntaxTrees.Values)
        {
            var diagnostics = tree.GetDiagnostics(cancellationToken);

            foreach (var diagnostic in diagnostics)
            {
                if (diagnostic.Severity == DiagnosticSeverity.Error)
                    errors.Add(diagnostic.ToString());
            }
        }

        return new CheckResult
        {
            Name = "SourceSyntaxValid",
            Status = syntaxTrees.Count == 0
                ? CheckStatus.Skipped
                : (errors.Count == 0 ? CheckStatus.Passed : CheckStatus.Failed),
            Details = syntaxTrees.Count == 0
                ? "No source files found"
                : (errors.Count == 0 ? "No syntax errors found" : string.Join("; ", errors))
        };
    }

    private static bool IsExecutableProject(XDocument document)
    {
        string? outputType = document.Root!
            .Elements()
            .Where(element => element.Name.LocalName == "PropertyGroup")
            .SelectMany(group => group.Elements())
            .LastOrDefault(element => element.Name.LocalName == "OutputType")
            ?.Value.Trim();

        if (outputType != null)
            return outputType is "Exe" or "WinExe";

        string? sdk = document.Root.Attribute("Sdk")?.Value;

        return sdk is "Microsoft.NET.Sdk.Web" or "Microsoft.NET.Sdk.Worker";
    }

    private static bool HasEntryPoint(SyntaxTree tree)
    {
        var root = tree.GetRoot();

        if (root.ChildNodes().OfType<GlobalStatementSyntax>().Any())
            return true;

        return root.DescendantNodes().OfType<MethodDeclarationSyntax>()
            .Any(IsValidMainMethod);
    }

    private static bool IsValidMainMethod(MethodDeclarationSyntax method)
    {
        // проверка имени метода
        if (method.Identifier.ValueText != "Main")
            return false;

        // проверка на статичность метода
        if (!method.Modifiers.Any(SyntaxKind.StaticKeyword))
            return false;

        // проверка на не обобщённость (generic)
        if (method.TypeParameterList != null)
            return false;

        // должно быть тело или expression body
        if (method.Body == null && method.ExpressionBody == null)
            return false;

        // проверка на ненахождение внутри обобщённого типа
        if (method.Ancestors()
            .OfType<TypeDeclarationSyntax>()
            .Any(type => type.TypeParameterList != null))
        {
            return false;
        }

        // проверка допустимости возвращаемого типа
        string returnType = method.ReturnType
            .WithoutTrivia().ToFullString();

        if (returnType is not ("void" or "int" or "Task" or "Task<int>" or
            "System.Threading.Tasks.Task" or "System.Threading.Tasks.Task<int>"))
        {
            return false;
        }

        // асинхронный Main должен возвращать Task или Task<int>
        if (method.Modifiers.Any(SyntaxKind.AsyncKeyword) && returnType is "void" or "int")
        {
            return false;
        }

        var parameters = method.ParameterList.Parameters;

        // метод может иметь <= 1 параметров
        if (parameters.Count == 0)
            return true;

        if (parameters.Count != 1)
            return false;

        var parameter = parameters[0];

        // запрет на модификаторы параметра, кроме params
        if (parameter.Modifiers.Any(modifier =>
            !modifier.IsKind(SyntaxKind.ParamsKeyword)))
        {
            return false;
        }

        // единственный параметр должен быть массивом строк
        string? parameterType = parameter.Type?.WithoutTrivia().ToFullString();
        return parameterType is "string[]" or "String[]" or "System.String[]";
    }

    private static CheckResult CheckEntryPointExists(
        Dictionary<ZipArchiveEntry, XDocument> projects,
        Dictionary<ZipArchiveEntry, List<ZipArchiveEntry>> sources,
        Dictionary<ZipArchiveEntry, SyntaxTree> syntaxTrees)
    {
        var errors = new List<string>();
        int executableCount = 0;

        foreach (var (project, document) in projects)
        {
            if (!IsExecutableProject(document))
                continue;

            executableCount++;

            bool hasEntryPoint = sources[project].Any(file => HasEntryPoint(syntaxTrees[file]));

            if (!hasEntryPoint)
                errors.Add($"{project.FullName}: no valid entry point found");
        }

        if (executableCount == 0)
            errors.Add("No executable projects found");

        return new CheckResult
        {
            Name = "EntryPointExists",
            Status = errors.Count == 0
                ? CheckStatus.Passed
                : CheckStatus.Failed,
            Details = errors.Count == 0
                ? "All executable projects have an entry point"
                : string.Join("; ", errors)
        };
    }
}
