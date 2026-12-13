using System.Net;
using FileAnalysisService.Exceptions;

namespace FileAnalysisService.Clients;

public class FileStoringClient : IFileStoringClient
{
    private readonly HttpClient _httpClient;
    private const long MaxArchiveSize = 50L * 1024 * 1024;

    public FileStoringClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<Stream?> GetArtifactAsync(
        Guid artifactId,
        CancellationToken cancellationToken = default)
    {
        // ограничение времени на весь процесс скачивания
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeoutCts.CancelAfter(_httpClient.Timeout);

        var token = timeoutCts.Token;

        try
        {
            // получение заголовков без загрузки тела ответа
            using var response = await _httpClient.GetAsync(
                $"artifacts/{artifactId}",
                HttpCompletionOption.ResponseHeadersRead,
                token);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();

            // предварительная проверка размера по заголовку
            if (response.Content.Headers.ContentLength > MaxArchiveSize)
                throw new ArtifactTooLargeException();

            using var stream = await response.Content.ReadAsStreamAsync(token);

            var content = new MemoryStream();

            try
            {
                var buffer = new byte[81920];
                int bytesRead;

                // последовательное чтение с контролем размера
                while ((bytesRead = await stream.ReadAsync(buffer.AsMemory(), token)) > 0)
                {
                    if (content.Length + bytesRead > MaxArchiveSize)
                        throw new ArtifactTooLargeException();

                    await content.WriteAsync(buffer.AsMemory(0, bytesRead), token);
                }

                content.Position = 0;

                return content;
            }
            catch
            {
                content.Dispose();
                throw;
            }
        }
        catch (OperationCanceledException exception)
            when (!cancellationToken.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException("Artifact retrieval timed out", exception);
        }
    }
}