namespace GTec.Application.Iso
{
    public interface IIsoDownloadFileNameService
    {
        string BuildStandardDocumentFileName(
            string? documentCode,
            string? documentName,
            string? versionNo,
            DateTime? publishDate,
            string? sourceFileName);

        string BuildRecordDocumentFileName(
            string? formCode,
            string? formName,
            string? referenceType,
            string? referenceNo,
            string? projectNo,
            string? departmentCode,
            string? employeeNo,
            DateTime? recordDate,
            int sequenceNo,
            string? sourceFileName);
    }
}
