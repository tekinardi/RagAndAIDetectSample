using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using MyAiChatApp.Application.Abstractions;
using MyAiChatApp.Domain.Entities;
using Microsoft.Extensions.Http;

namespace MyAiChatApp.Infrastructure.Services
{
    public class DoclingDocumentProcessor : IDocumentProcessor
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly string _pythonApiUrl;

        public DoclingDocumentProcessor(IHttpClientFactory httpClientFactory, Microsoft.Extensions.Configuration.IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _pythonApiUrl = configuration["PythonApi:BaseUrl"] ?? "http://localhost:8000";
        }

        public async Task<Document> ProcessDocumentAsync(Stream documentStream, string fileName, string contentType, CancellationToken cancellationToken = default)
        {
            var document = new Document
            {
                FileName = fileName,
                ContentType = contentType,
                Size = documentStream.Length
            };

            // Python Docling API'sinden hem Markdown'ı hem de akıllı parçaları al
            var result = await ExtractWithDoclingAsync(documentStream, fileName, cancellationToken);

            var validChunks = result.Chunks?
                .Where(c => !string.IsNullOrWhiteSpace(c.Text))
                .ToList();

            document.Chunks = validChunks?.Select((chunk, index) => new DocumentChunk
            {
                Text = chunk.Text,
                ChunkIndex = index,
                Document = document
            }).ToList() ?? new List<DocumentChunk>();

            return document;
        }

        private async Task<DoclingResponse> ExtractWithDoclingAsync(Stream stream, string fileName, CancellationToken cancellationToken)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromMinutes(10); // Docling ağır dökümanlarda zaman alabilir

            // Stream'i byte[]'e oku - retry senaryolarında stream tekrar tüketilebilsin
            stream.Position = 0;
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, cancellationToken);
            var fileBytes = ms.ToArray();

            using var content = new MultipartFormDataContent();
            var byteContent = new ByteArrayContent(fileBytes);
            content.Add(byteContent, "file", fileName);

            var response = await client.PostAsync($"{_pythonApiUrl}/convert", content, cancellationToken);
            
            if (!response.IsSuccessStatusCode)
            {
                var error = await response.Content.ReadAsStringAsync();
                throw new Exception($"Docling API hatası: {response.StatusCode} - {error}");
            }

            var result = await response.Content.ReadFromJsonAsync<DoclingResponse>(cancellationToken: cancellationToken);
            return result ?? throw new Exception("Docling API'den boş yanıt döndü.");
        }

        private record DoclingChunk(string Text, object Metadata);
        private record DoclingResponse(string Markdown, List<DoclingChunk>? Chunks, object Metadata);
    }
}
