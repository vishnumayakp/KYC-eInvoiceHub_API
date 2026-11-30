namespace KYC_eInvoiceHub.Business.Interfaces
{
    public interface IFileStorageService
    {
        Task<string> SaveAsync(Stream stream, int supplierId, string originalName, CancellationToken cancellationToken = default);
        Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default);
        Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
        Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken = default);
        string GetFullPath(string storageKey);
    }
}
