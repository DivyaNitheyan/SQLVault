namespace SQLVault.API.Models
{
    public class ServerPathDecryptRequest
    {
        public string FilePath { get; set; } = string.Empty;
        public string EncryptionKey { get; set; } = string.Empty;
    }
}

public class ChunkedDecryptRequest
{
    public string FilePath { get; set; } = string.Empty;
    public string EncryptionKey { get; set; } = string.Empty;
    public long? ChunkSizeMB { get; set; } = 1024; // Default 1GB chunks
}