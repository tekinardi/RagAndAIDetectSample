using System;
using MyAiChatApp.Domain.Common;

namespace MyAiChatApp.Domain.Entities
{
    public class DocumentChunk : BaseEntity
    {
        public Guid DocumentId { get; set; }
        public string Text { get; set; } = string.Empty;
        public Pgvector.Vector? Embedding { get; set; }
        public int ChunkIndex { get; set; }
        public Document Document { get; set; } = null!;
    }
}
