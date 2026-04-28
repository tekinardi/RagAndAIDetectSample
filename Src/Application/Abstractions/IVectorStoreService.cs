using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MyAiChatApp.Domain.Entities;

namespace MyAiChatApp.Application.Abstractions
{
    public interface IVectorStoreService
    {
        Task SaveChunksAsync(Document document, CancellationToken cancellationToken = default);
        Task<IEnumerable<DocumentChunk>> SearchSimilarChunksAsync(string query, int topK = 5, List<Guid>? documentIds = null, CancellationToken cancellationToken = default);
        Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default);
    }
}
