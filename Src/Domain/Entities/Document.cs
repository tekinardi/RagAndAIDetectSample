using System;
using MyAiChatApp.Domain.Common;

namespace MyAiChatApp.Domain.Entities
{
    public class Document : BaseEntity
    {
        public string FileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public long Size { get; set; }
        public byte[]? ImageData { get; set; }
        public string? ImageMimeType { get; set; }
        public List<DocumentChunk> Chunks { get; set; } = new();
    }
}
