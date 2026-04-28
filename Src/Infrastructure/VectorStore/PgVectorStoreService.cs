using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using MyAiChatApp.Application.Abstractions;
using MyAiChatApp.Domain.Entities;
using MyAiChatApp.Infrastructure.Data;
using Pgvector.EntityFrameworkCore;

namespace MyAiChatApp.Infrastructure.VectorStore
{
    public class PgVectorStoreService : IVectorStoreService
    {
        private readonly AppDbContext _dbContext;
        private readonly IEmbeddingGenerator<string, Embedding<float>> _embeddingGenerator;

        public PgVectorStoreService(AppDbContext dbContext, IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator)
        {
            _dbContext = dbContext;
            _embeddingGenerator = embeddingGenerator;
        }

        public async Task SaveChunksAsync(Document document, CancellationToken cancellationToken = default)
        {
            if (document.Chunks != null)
            {
                foreach (var chunk in document.Chunks)
                {
                    if (chunk.Embedding == null)
                    {
                        var embedding = await GenerateEmbeddingAsync(chunk.Text, cancellationToken);
                        chunk.Embedding = new Pgvector.Vector(embedding);
                    }
                }
            }

            _dbContext.Documents.Add(document);
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        public async Task<IEnumerable<DocumentChunk>> SearchSimilarChunksAsync(string query, int topK = 5, List<Guid>? documentIds = null, CancellationToken cancellationToken = default)
        {
            var queryEmbedding = await GenerateEmbeddingAsync(query, cancellationToken);
            var vector = new Pgvector.Vector(queryEmbedding);

            var queryBuilder = _dbContext.DocumentChunks.AsQueryable();

            if (documentIds != null && documentIds.Any())
            {
                queryBuilder = queryBuilder.Where(c => documentIds.Contains(c.DocumentId));
            }

            return await queryBuilder
                .OrderBy(e => e.Embedding!.CosineDistance(vector))
                .Take(topK)
                .Include(e => e.Document)
                .ToListAsync(cancellationToken);
        }

        public async Task<float[]> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
        {
            var result = await _embeddingGenerator.GenerateAsync(text, cancellationToken: cancellationToken);
            return result.Vector.ToArray();
        }
    }
}
