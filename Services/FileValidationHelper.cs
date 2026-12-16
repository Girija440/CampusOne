using System.IO.Compression;

namespace CampusOne.Services
{
    /// <summary>
    /// Shared file signature, ZIP/OOXML structure, text-content, and root-path containment helpers.
    /// </summary>
    public static class FileValidationHelper
    {
        public static bool HasValidFileSignature(IFormFile file, string ext)
        {
            if (file == null || file.Length == 0 || string.IsNullOrWhiteSpace(ext))
            {
                return false;
            }

            Span<byte> header = stackalloc byte[8];
            using var stream = file.OpenReadStream();
            var totalRead = 0;
            while (totalRead < header.Length)
            {
                var n = stream.Read(header[totalRead..]);
                if (n == 0) break;
                totalRead += n;
            }

            if (totalRead == 0)
            {
                return false;
            }

            return ext.ToLowerInvariant() switch
            {
                ".pdf" => totalRead >= 4
                          && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46,

                ".png" => totalRead >= 8
                          && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                          && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,

                ".jpg" or ".jpeg" => totalRead >= 3
                                     && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

                ".doc" => totalRead >= 8
                          && header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0
                          && header[4] == 0xA1 && header[5] == 0xB1 && header[6] == 0x1A && header[7] == 0xE1,

                ".zip" => totalRead >= 4
                          && header[0] == 0x50 && header[1] == 0x4B
                          && ((header[2] == 0x03 && header[3] == 0x04) || (header[2] == 0x05 && header[3] == 0x06)),

                ".docx" => totalRead >= 4
                           && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04
                           && ValidateDocxStructure(stream),

                ".txt" => ValidatePlainTextStream(stream, header[..totalRead]),

                _ => false
            };
        }

        public static bool IsPathWithinRoot(string candidatePath, string allowedRoot)
        {
            if (string.IsNullOrWhiteSpace(candidatePath) || string.IsNullOrWhiteSpace(allowedRoot))
            {
                return false;
            }

            var fullPath = Path.GetFullPath(candidatePath);
            var fullRoot = Path.GetFullPath(allowedRoot)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            return fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ValidateDocxStructure(Stream stream)
        {
            try
            {
                stream.Position = 0;
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
                var hasContentTypes = archive.Entries.Any(e =>
                    string.Equals(e.FullName, "[Content_Types].xml", StringComparison.OrdinalIgnoreCase));
                var hasWordDir = archive.Entries.Any(e =>
                    e.FullName.StartsWith("word/", StringComparison.OrdinalIgnoreCase));
                return hasContentTypes && hasWordDir;
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }

        private static bool ValidatePlainTextStream(Stream stream, ReadOnlySpan<byte> prefix)
        {
            if (ContainsDisallowedTextByte(prefix))
            {
                return false;
            }

            var buffer = new byte[4096];
            int read;
            while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (ContainsDisallowedTextByte(buffer.AsSpan(0, read)))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool ContainsDisallowedTextByte(ReadOnlySpan<byte> bytes)
        {
            foreach (var b in bytes)
            {
                if (b == 0x00 || (b < 0x20 && b is not (byte)'\t' and not (byte)'\n' and not (byte)'\r' and not (byte)'\f'))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

