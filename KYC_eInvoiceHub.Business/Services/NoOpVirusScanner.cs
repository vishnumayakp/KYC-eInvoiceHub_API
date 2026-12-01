using KYC_eInvoiceHub.Business.Interfaces;

namespace KYC_eInvoiceHub.Business.Services
{
    /// <summary>
    /// Default no-op virus scanner for development/environments without an attached AV engine.
    /// Replace in DI (Program.cs) with a ClamAV or Defender scanner in production.
    /// </summary>
    public class NoOpVirusScanner : IVirusScanner
    {
        public Task<VirusScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken = default)
        {
            return Task.FromResult(new VirusScanResult { IsClean = true });
        }
    }
}
