namespace GTec.Application.Storage.Dtos;
// Persisted in the existing central Audit before Commit. Never exposed to ordinary UI.
public sealed record FileDeletionTicket(int FileMasterId, string BucketName, string OriginalObjectName, string QuarantineObjectName);
