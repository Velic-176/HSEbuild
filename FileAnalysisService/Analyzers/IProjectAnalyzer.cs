namespace FileAnalysisService.Analyzers;

public interface IProjectAnalyzer
{
    /// <param name="content">
    /// Readable and seekable stream positioned at the beginning
    /// </param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <exception cref="ArgumentException">
    /// The stream does not satisfy the required conditions
    /// </exception>
    Task<AnalysisResult> AnalyzeAsync(
        Stream content,
        CancellationToken cancellationToken = default);
}