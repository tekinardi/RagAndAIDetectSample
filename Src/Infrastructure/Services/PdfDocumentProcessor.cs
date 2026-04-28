using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using iText.Kernel.Pdf;
using iText.Kernel.Pdf.Canvas.Parser;
using iText.Kernel.Pdf.Canvas.Parser.Listener;
using MyAiChatApp.Application.Abstractions;
using MyAiChatApp.Domain.Entities;

namespace MyAiChatApp.Infrastructure.Services
{
    public class PdfDocumentProcessor : IDocumentProcessor
    {
        public Task<Document> ProcessDocumentAsync(Stream documentStream, string fileName, string contentType, CancellationToken cancellationToken = default)
        {
            var document = new Document
            {
                FileName = fileName,
                ContentType = contentType,
                Size = documentStream.Length
            };

            var text = ExtractTextFromPdf(documentStream);
            var chunks = CreateChunks(text, 1000, 200);

            document.Chunks = chunks.Select((text, index) => new DocumentChunk
            {
                Text = text,
                ChunkIndex = index,
                Document = document
            }).ToList();

            return Task.FromResult(document);
        }

        private string ExtractTextFromPdf(Stream stream)
        {
            stream.Position = 0;
            using var reader = new PdfReader(stream);
            using var pdfDoc = new PdfDocument(reader);
            var text = new System.Text.StringBuilder();

            for (int i = 1; i <= pdfDoc.GetNumberOfPages(); i++)
            {
                var page = pdfDoc.GetPage(i);
                var strategy = new LocationTextExtractionStrategy();
                var pageText = PdfTextExtractor.GetTextFromPage(page, strategy);
                
                // Add page header for context
                text.AppendLine($"--- Sayfa {i} ---");
                text.AppendLine(pageText);
                text.AppendLine();
            }

            // Normalizasyon: Çoklu boşluk ve satır sonlarını temizle
            var rawText = text.ToString();
            rawText = Regex.Replace(rawText, @"(\r\n|\n){3,}", "\n\n"); // 3+ satırı 2'ye düşür
            return rawText;
        }

        private List<string> CreateChunks(string text, int maxChunkSize, int overlapSize)
        {
            if (string.IsNullOrWhiteSpace(text)) return new List<string>();

            var chunks = new List<string>();
            // Paragraflara (veya sayfa ayıraçlarına) göre böl
            var paragraphs = text.Split(new[] { "\n\n", "\r\n\r\n" }, StringSplitOptions.None);
            var currentChunk = new System.Text.StringBuilder();

            foreach (var para in paragraphs)
            {
                var p = para.Trim();
                if (string.IsNullOrEmpty(p)) continue;

                // Eğer paragraf tek başına maxChunkSize'dan büyükse, satır bazlı böl
                if (p.Length > maxChunkSize)
                {
                    var lines = p.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var line in lines)
                    {
                        if (currentChunk.Length + line.Length > maxChunkSize && currentChunk.Length > 0)
                        {
                            AddChunk(chunks, currentChunk, overlapSize);
                        }
                        currentChunk.AppendLine(line);
                    }
                }
                else
                {
                    if (currentChunk.Length + p.Length > maxChunkSize && currentChunk.Length > 0)
                    {
                        AddChunk(chunks, currentChunk, overlapSize);
                    }
                    currentChunk.AppendLine(p);
                    currentChunk.AppendLine(); // Paragraf arası boşluk
                }
            }

            if (currentChunk.Length > 0)
                chunks.Add(currentChunk.ToString().Trim());

            return chunks;
        }

        private void AddChunk(List<string> chunks, System.Text.StringBuilder currentChunk, int overlapSize)
        {
            var chunkText = currentChunk.ToString().Trim();
            chunks.Add(chunkText);

            // Overlap için son kısmını sakla (akıllı overlap: son birkaç satır)
            var lines = chunkText.Split('\n');
            currentChunk.Clear();
            
            var overlapContent = new List<string>();
            var currentOverlapLen = 0;
            
            for (int i = lines.Length - 1; i >= 0 && currentOverlapLen < overlapSize; i--)
            {
                overlapContent.Insert(0, lines[i]);
                currentOverlapLen += lines[i].Length + 1;
            }

            foreach (var line in overlapContent)
            {
                currentChunk.AppendLine(line);
            }
        }
    }
}
