namespace KYC_eInvoiceHub.Business.Services
{
    public class FileValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public string ContentType { get; set; } = string.Empty;
        public string SanitizedFileName { get; set; } = string.Empty;
        public string Extension { get; set; } = string.Empty;
    }

    public static class FileValidator
    {
        private static readonly byte[] PdfMagic = new byte[] { 0x25, 0x50, 0x44, 0x46 }; // %PDF
        private static readonly byte[] PngMagic = new byte[] { 0x89, 0x50, 0x4E, 0x47 }; // .PNG
        private static readonly byte[] JpegMagic = new byte[] { 0xFF, 0xD8, 0xFF };

        public static FileValidationResult Validate(
            Stream stream,
            string fileName,
            string? clientContentType,
            long maxSizeBytes = 5 * 1024 * 1024,
            string[]? allowedExtensions = null)
        {
            allowedExtensions ??= new[] { ".pdf", ".jpg", ".jpeg", ".png" };

            if (string.IsNullOrWhiteSpace(fileName))
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = "File name is required." };
            }

            // Check for control characters (including null char)
            if (fileName.Any(c => char.IsControl(c) || c == '\0' || c < 32))
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = "File name contains invalid control characters." };
            }

            // Reject double extensions (e.g., file.pdf.exe, invoice.docx.pdf)
            var pureName = fileName;
            var slashIdx = Math.Max(pureName.LastIndexOf('/'), pureName.LastIndexOf('\\'));
            if (slashIdx >= 0) pureName = pureName.Substring(slashIdx + 1);

            var dotCount = pureName.Count(c => c == '.');
            if (dotCount > 1)
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = "Double file extensions are not allowed." };
            }

            var extension = Path.GetExtension(fileName)?.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(extension) || !allowedExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = $"File extension '{extension}' is not allowed." };
            }

            if (stream == null || stream.Length == 0)
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = "Uploaded file is empty." };
            }

            if (stream.Length > maxSizeBytes)
            {
                var maxMb = maxSizeBytes / (1024 * 1024);
                return new FileValidationResult { IsValid = false, ErrorMessage = $"File exceeds maximum allowed size of {maxMb}MB." };
            }

            // Check Magic Bytes
            var header = new byte[8];
            var originalPos = stream.CanSeek ? stream.Position : 0;
            if (stream.CanSeek) stream.Position = 0;

            int bytesRead = stream.Read(header, 0, header.Length);
            if (stream.CanSeek) stream.Position = originalPos;

            if (bytesRead < 4)
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = "File is too small or corrupted." };
            }

            string detectedContentType;
            if (MatchesHeader(header, PdfMagic))
            {
                if (extension != ".pdf")
                {
                    return new FileValidationResult { IsValid = false, ErrorMessage = "File signature does not match its extension." };
                }
                detectedContentType = "application/pdf";
            }
            else if (MatchesHeader(header, PngMagic))
            {
                if (extension != ".png")
                {
                    return new FileValidationResult { IsValid = false, ErrorMessage = "File signature does not match its extension." };
                }
                detectedContentType = "image/png";
            }
            else if (MatchesHeader(header, JpegMagic))
            {
                if (extension != ".jpg" && extension != ".jpeg")
                {
                    return new FileValidationResult { IsValid = false, ErrorMessage = "File signature does not match its extension." };
                }
                detectedContentType = "image/jpeg";
            }
            else
            {
                return new FileValidationResult { IsValid = false, ErrorMessage = "File content does not match any accepted format (PDF, PNG, JPEG)." };
            }

            var rawBaseName = Path.GetFileNameWithoutExtension(fileName);
            var sanitizedBaseName = SanitizeName(rawBaseName);
            if (string.IsNullOrWhiteSpace(sanitizedBaseName))
            {
                sanitizedBaseName = "document";
            }
            if (sanitizedBaseName.Length > 190)
            {
                sanitizedBaseName = sanitizedBaseName.Substring(0, 190);
            }

            var sanitizedFullName = sanitizedBaseName + extension;

            return new FileValidationResult
            {
                IsValid = true,
                ContentType = detectedContentType,
                SanitizedFileName = sanitizedFullName,
                Extension = extension
            };
        }

        private static bool MatchesHeader(byte[] buffer, byte[] signature)
        {
            if (buffer.Length < signature.Length) return false;
            for (int i = 0; i < signature.Length; i++)
            {
                if (buffer[i] != signature[i]) return false;
            }
            return true;
        }

        private static string SanitizeName(string name)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var cleaned = new string(name.Where(c => !invalidChars.Contains(c) && !char.IsControl(c)).ToArray()).Trim();
            return cleaned;
        }
    }
}
