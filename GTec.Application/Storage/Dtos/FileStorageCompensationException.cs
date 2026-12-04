namespace GTec.Application.Storage.Dtos;

// A prepared upload could not clean its own object. Callers must not report complete cleanup.
public sealed class FileStorageCompensationException : Exception
{
    public FileStorageCompensationException(string objectName, Exception innerException)
        : base("Storage compensation incomplete.", innerException) => ObjectName = objectName;
    public string ObjectName { get; }
}
