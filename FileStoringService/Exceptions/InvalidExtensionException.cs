namespace FileStoringService.Exceptions;

public class InvalidExtensionException : Exception
{
    public InvalidExtensionException()
        : base("Invalid file extension") { }
}