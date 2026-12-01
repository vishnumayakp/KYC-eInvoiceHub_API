using KYC_eInvoiceHub.Business.DTOs.SupplierForm;

namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface ISubmissionService
    {
        Task<SubmissionValidationReportDto> ValidateForSubmissionAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<SubmitFormResponseDto> SubmitAsync(int supplierId, CancellationToken cancellationToken = default);
    }

    public interface ISubmissionSnapshotStore
    {
        Task<SubmissionSnapshotRecordDto> SaveSnapshotAsync(int supplierId, int version, string submissionReference, DateTime submittedAt, string dataJson, string dataHash, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<SubmissionSnapshotRecordDto>> GetSnapshotsForSupplierAsync(int supplierId, CancellationToken cancellationToken = default);
        Task<SubmissionSnapshotRecordDto?> GetSnapshotByVersionAsync(int supplierId, int version, CancellationToken cancellationToken = default);
    }

    public class InvalidSubmissionStateException : Exception
    {
        public string Code { get; }

        public InvalidSubmissionStateException(string code, string message) : base(message)
        {
            Code = code;
        }
    }

    public class SubmissionValidationException : Exception
    {
        public SubmissionValidationReportDto Report { get; }

        public SubmissionValidationException(SubmissionValidationReportDto report)
            : base("Form validation failed for final submission.")
        {
            Report = report;
        }
    }
}

