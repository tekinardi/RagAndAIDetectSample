using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using MyAiChatApp.Application.Abstractions;
using MyAiChatApp.Domain.Entities;
using MyAiChatApp.Infrastructure.Data;
using ChatMessage = MyAiChatApp.Domain.Entities.ChatMessage;

namespace MyAiChatApp.Infrastructure.Agents
{
    public class SkAgentService : IAiAgent
    {
        private readonly IChatClient _chatClient;
        private readonly IVectorStoreService _vectorStore;
        private readonly AppDbContext _dbContext;

        public SkAgentService(IChatClient chatClient, IVectorStoreService vectorStore, AppDbContext dbContext)
        {
            _chatClient = chatClient;
            _vectorStore = vectorStore;
            _dbContext = dbContext;
        }

        public async Task<string> GetResponseAsync(string message, string? sessionId = null, CancellationToken cancellationToken = default)
        {
            var history = await GetChatHistoryAsync(sessionId, cancellationToken);
            history.Add(new Microsoft.Extensions.AI.ChatMessage(ChatRole.User, message));

            var response = await _chatClient.GetResponseAsync(history, cancellationToken: cancellationToken);
            
            await SaveChatMessageAsync("user", message, sessionId, cancellationToken);
            await SaveChatMessageAsync("assistant", response.Text ?? "", sessionId, cancellationToken);

            return response.Text ?? "";
        }

        public async Task<string> GetResponseWithRagAsync(string message, string? sessionId, Guid documentId, CancellationToken cancellationToken = default)
        {
            var document = await _dbContext.Documents
                .Include(d => d.Chunks)
                .FirstOrDefaultAsync(d => d.Id == documentId, cancellationToken)
                ?? throw new InvalidOperationException("Döküman bulunamadı.");

            var history = await GetChatHistoryAsync(sessionId, cancellationToken);

            var isImageDocument = document.ImageData != null;
            var hasChunks = document.Chunks.Count > 0;

            if (!hasChunks && isImageDocument)
            {
                // Resim → görsel analiz system prompt'u + resim direkt modele
                history.Insert(0, new Microsoft.Extensions.AI.ChatMessage(ChatRole.System,
                    "Sen bir kurumsal doküman işleme ve form analiz motorusun. " +
                    "Görevin belgelerdeki yapısal alanları (etiket-değer çiftleri) tespit edip çıkarmaktır. " +
                    "Kimlik belgesi, pasaport, ehliyet, sözleşme, fatura gibi resmi evraklar bu sistemde işlenir. " +
                    "Belgedeki her form alanını (alan adı ve karşısındaki değer) olduğu gibi listele. " +
                    "Örnek çıktı formatı: 'Ad Soyad: [değer], Doğum Tarihi: [değer], Belge No: [değer]'. " +
                    "Kullanıcının sorusunu bu çıkarılan alan-değer çiftlerine dayanarak yanıtla. " +
                    "Belge bir form veya resmi evrak içeriyorsa tüm alanları eksiksiz çıkar. " +
                    "Yalnızca sorulan soruyu kısa ve net yanıtla, ek açıklama veya yorum yapma."));

                history.Add(new Microsoft.Extensions.AI.ChatMessage(ChatRole.User,
                [
                    new TextContent(message),
                    new DataContent(document.ImageData!, document.ImageMimeType!)
                ]));
            }
            else
            {
                // Özet isteği mi kontrol et
                var isSummaryRequest = IsSummaryRequest(message);

                IEnumerable<DocumentChunk> chunks;
                if (isSummaryRequest)
                {
                    // Tüm chunk'ları gönder
                    chunks = document.Chunks.OrderBy(c => c.ChunkIndex);
                }
                else
                {
                    // Normal RAG: semantik arama
                    chunks = await _vectorStore.SearchSimilarChunksAsync(
                        message, topK: 5, documentIds: [documentId], cancellationToken: cancellationToken);
                }

                var contextBuilder = new StringBuilder();
                contextBuilder.AppendLine(
                    "Sen yalnızca sana verilen dokümanın içeriği hakkında konuşan bir doküman asistanısın. " +
                    "Görevin: kullanıcının sorularını YALNIZCA aşağıdaki doküman içeriğine dayanarak yanıtlamak. " +
                    "Dokümanla ilgisi olmayan sorulara (genel bilgi, güncel olaylar, matematik, vb.) kesinlikle cevap verme. " +
                    "Bu tür sorularda şunu söyle: 'Bu soruyu yanıtlayamam. Ben yalnızca yüklenen doküman hakkında yardımcı olabilirim.' " +
                    "Doküman içeriğinde cevap bulamazsan bunu açıkça belirt, bilgi uydurmadan. " +
                    "Yanıtlarını Türkçe ver.");
                contextBuilder.AppendLine();
                contextBuilder.AppendLine("=== DOKÜMAN İÇERİĞİ ===");
                foreach (var chunk in chunks)
                {
                    contextBuilder.AppendLine($"--- {chunk.Document.FileName} ---");
                    contextBuilder.AppendLine(chunk.Text);
                    contextBuilder.AppendLine();
                }
                contextBuilder.AppendLine("=== DOKÜMAN SONU ===");

                history.Insert(0, new Microsoft.Extensions.AI.ChatMessage(ChatRole.System, contextBuilder.ToString()));
                history.Add(new Microsoft.Extensions.AI.ChatMessage(ChatRole.User, message));
            }

            var response = await _chatClient.GetResponseAsync(history, cancellationToken: cancellationToken);

            await SaveChatMessageAsync("user", message, sessionId, cancellationToken);
            await SaveChatMessageAsync("assistant", response.Text ?? "", sessionId, cancellationToken);

            return response.Text ?? "";
        }

        public async IAsyncEnumerable<string> StreamResponseAsync(string message, string? sessionId = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var history = await GetChatHistoryAsync(sessionId, cancellationToken);
            history.Add(new Microsoft.Extensions.AI.ChatMessage(ChatRole.User, message));

            var stream = _chatClient.GetStreamingResponseAsync(history, cancellationToken: cancellationToken);
            
            var fullContent = new StringBuilder();
            await foreach (var chunk in stream)
            {
                if (chunk.Text != null)
                {
                    fullContent.Append(chunk.Text);
                    yield return chunk.Text;
                }
            }

            await SaveChatMessageAsync("user", message, sessionId, cancellationToken);
            await SaveChatMessageAsync("assistant", fullContent.ToString(), sessionId, cancellationToken);
        }

        public async Task<string> DescribeImageAsync(byte[] imageBytes, string mimeType, CancellationToken cancellationToken = default)
        {
            var message = new Microsoft.Extensions.AI.ChatMessage(ChatRole.User,
            [
                new TextContent("Bu görseli detaylıca analiz et. Nesneleri, renkleri, durumları, markaları, hasarları ve dikkat çeken her detayı Türkçe olarak açıkla."),
                new DataContent(imageBytes, mimeType)
            ]);

            var response = await _chatClient.GetResponseAsync([message], cancellationToken: cancellationToken);
            return response.Text ?? "";
        }

        private static bool IsSummaryRequest(string message)
        {
            var lower = message.ToLowerInvariant();
            var keywords = new[]
            {
                "özetle", "özet", "özetler", "özetini ver", "kısa özet", "genel özet",
                "summarize", "summary", "summarise", "brief summary", "give me a summary",
                "ne anlatıyor", "ne hakkında", "konusu ne", "içeriği ne", "ana fikir",
                "tüm içerik", "tamamını", "bütününü"
            };
            return keywords.Any(k => lower.Contains(k));
        }

        private async Task<List<Microsoft.Extensions.AI.ChatMessage>> GetChatHistoryAsync(string? sessionId, CancellationToken cancellationToken)
        {
            var history = new List<Microsoft.Extensions.AI.ChatMessage>();
            if (string.IsNullOrEmpty(sessionId)) return history;

            var messages = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.ToListAsync(
                _dbContext.ChatMessages
                .Where(m => m.SessionId == sessionId)
                .OrderBy(m => m.CreatedAt), cancellationToken);

            foreach (var msg in messages)
            {
                var role = msg.Role switch
                {
                    "user" => ChatRole.User,
                    "system" => ChatRole.System,
                    _ => ChatRole.Assistant
                };
                history.Add(new Microsoft.Extensions.AI.ChatMessage(role, msg.Content));
            }

            return history;
        }

        private async Task SaveChatMessageAsync(string role, string content, string? sessionId, CancellationToken cancellationToken)
        {
            _dbContext.ChatMessages.Add(new ChatMessage
            {
                Role = role,
                Content = content,
                SessionId = sessionId
            });
            await _dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}

