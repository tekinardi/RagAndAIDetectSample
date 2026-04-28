using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using MyAiChatApp.Domain.Entities;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace MyAiChatApp.Infrastructure.Data
{
    public class AppDbContext : DbContext
    {
        public DbSet<Document> Documents => Set<Document>();
        public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();
        public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

        private readonly int _embeddingDimensions;

        public AppDbContext(DbContextOptions<AppDbContext> options, IConfiguration configuration) : base(options)
        {
            _embeddingDimensions = configuration.GetValue<int>("OpenAI:EmbeddingDimensions", 1536);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.HasPostgresExtension("vector");

            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<Document>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.FileName).IsRequired();
                entity.HasMany(e => e.Chunks)
                      .WithOne(e => e.Document)
                      .HasForeignKey(e => e.DocumentId)
                      .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<DocumentChunk>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Text).IsRequired();
                entity.Property(e => e.Embedding).HasColumnType($"vector({_embeddingDimensions})");
            });

            modelBuilder.Entity<ChatMessage>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.Property(e => e.Content).IsRequired();
            });
        }
    }
}
