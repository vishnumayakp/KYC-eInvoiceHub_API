namespace KYC_eInvoiceHub.Business.Interfaces
{
    public class VirusScanResult
    {
        public bool IsClean { get; set; } = true;
        public string? ThreatName { get; set; }
    }

    /// <summary>
    /// Extensibility hook for antivirus/malware scanning on uploaded supplier documents.
    /// Production deployments can swap NoOpVirusScanner for ClamAV / Microsoft Defender / ICAP.
    /// </summary>
    public interface IVirusScanner
    {
        Task<VirusScanResult> ScanAsync(Stream content, string fileName, CancellationToken cancellationToken = default);
    }
}
