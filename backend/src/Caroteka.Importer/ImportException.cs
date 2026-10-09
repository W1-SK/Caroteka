namespace Caroteka.Importer;

// An unexpected problem in the source data (unknown _mod op, broken _copy reference, ...). It fails the
// whole import, unlike expected skips which are only reported.
public sealed class ImportException : Exception
{
    public ImportException()
    {
    }

    public ImportException(string message)
        : base(message)
    {
    }

    public ImportException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
