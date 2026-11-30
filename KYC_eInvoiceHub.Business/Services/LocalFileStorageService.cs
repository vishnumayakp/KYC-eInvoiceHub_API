using KYC_eInvoiceHub.Business.Interfaces;
using Microsoft.Extensions.Configuration;

namespace KYC_eInvoiceHub.Business.Services
{
    public class LocalFileStorageService : IFileStorageService
    {
        private readonly string _rootPath;

        public LocalFileStorageService(IConfiguration configuration)
        {
            var configuredPath = configuration["FileStorage:RootPath"] ?? "Storage/SupplierDocuments";
            _rootPath = Path.GetFullPath(configuredPath);
            if (!Directory.Exists(_rootPath))
            {
                Directory.CreateDirectory(_rootPath);
            }
        }

        public LocalFileStorageService(string rootPath)
        {
            _rootPath = Path.GetFullPath(rootPath);
            if (!Directory.Exists(_rootPath))
            {
                Directory.CreateDirectory(_rootPath);
            }
        }

        public string GetFullPath(string storageKey)
        {
            if (string.IsNullOrWhiteSpace(storageKey))
            {
                throw new ArgumentException("Storage key cannot be empty.", nameof(storageKey));
            }

            // Normalize path separators
            var normalizedKey = storageKey.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var combinedPath = Path.GetFullPath(Path.Combine(_rootPath, normalizedKey));

            // Prevent path traversal
            if (!combinedPath.StartsWith(_rootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(combinedPath, _rootPath, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException("Invalid storage key (path traversal detected).");
            }

            return combinedPath;
        }

        public async Task<string> SaveAsync(Stream stream, int supplierId, string originalName, CancellationToken cancellationToken = default)
        {
            if (stream == null || stream.Length == 0)
            {
                throw new ArgumentException("Stream cannot be null or empty.", nameof(stream));
            }

            var extension = Path.GetExtension(originalName)?.ToLowerInvariant() ?? string.Empty;
            var safeGuid = Guid.NewGuid().ToString("N");
            var fileName = $"{safeGuid}{extension}";
            var relativeKey = Path.Combine(supplierId.ToString(), fileName).Replace('\\', '/');

            var targetSupplierDir = Path.Combine(_rootPath, supplierId.ToString());
            if (!Directory.Exists(targetSupplierDir))
            {
                Directory.CreateDirectory(targetSupplierDir);
            }

            var finalPath = GetFullPath(relativeKey);
            var tempPath = Path.Combine(targetSupplierDir, $"{safeGuid}.tmp");

            try
            {
                if (stream.CanSeek)
                {
                    stream.Position = 0;
                }

                using (var fs = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true))
                {
                    await stream.CopyToAsync(fs, cancellationToken);
                }

                // Atomic move
                File.Move(tempPath, finalPath, overwrite: true);
                return relativeKey;
            }
            catch
            {
                // Clean up partial temp file if failed
                if (File.Exists(tempPath))
                {
                    try { File.Delete(tempPath); } catch { }
                }
                throw;
            }
        }

        public Task<Stream> OpenReadAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            var fullPath = GetFullPath(storageKey);
            if (!File.Exists(fullPath))
            {
                throw new FileNotFoundException("Stored file not found.", storageKey);
            }

            var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            return Task.FromResult<Stream>(fs);
        }

        public Task<bool> DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            try
            {
                var fullPath = GetFullPath(storageKey);
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    return Task.FromResult(true);
                }
                return Task.FromResult(false);
            }
            catch
            {
                return Task.FromResult(false);
            }
        }

        public Task<bool> ExistsAsync(string storageKey, CancellationToken cancellationToken = default)
        {
            try
            {
                var fullPath = GetFullPath(storageKey);
                return Task.FromResult(File.Exists(fullPath));
            }
            catch
            {
                return Task.FromResult(false);
            }
        }
    }
}
