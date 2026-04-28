using Microsoft.AspNetCore.Mvc;
using MyAiChatApp.Application.Abstractions;
using MyAiChatApp.Domain.Entities;
using System.Collections.Generic;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;

namespace MyAiChatApp.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DocumentController : ControllerBase
    {
        private readonly IDocumentProcessor _processor;
        private readonly IVectorStoreService _vectorStore;

        private static readonly HashSet<string> ImageExtensions = new()
        {
            ".jpg", ".jpeg", ".png", ".webp", ".gif", ".bmp"
        };

        public DocumentController(IDocumentProcessor processor, IVectorStoreService vectorStore)
        {
            _processor = processor;
            _vectorStore = vectorStore;
        }

        [HttpPost("upload")]
        public async Task<IActionResult> Upload(IFormFile file, CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0) return BadRequest("File is empty.");

            var ext = Path.GetExtension(file.FileName).ToLower();
            var isImage = ImageExtensions.Contains(ext);
            var mimeType = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png"            => "image/png",
                ".webp"           => "image/webp",
                ".gif"            => "image/gif",
                ".bmp"            => "image/bmp",
                _                 => null
            };

            using var fileMs = new System.IO.MemoryStream();
            await file.CopyToAsync(fileMs, cancellationToken);
            var fileBytes = fileMs.ToArray();

            // Python API her dosya türü için çalışır — chunk kararını o verir
            using var stream = new System.IO.MemoryStream(fileBytes);
            var document = await _processor.ProcessDocumentAsync(stream, file.FileName, file.ContentType, cancellationToken);

            var hasChunks = document.Chunks != null && document.Chunks.Count > 0;
            Console.WriteLine($"[DocumentController] {file.FileName} → chunks={document.Chunks?.Count ?? 0}, isImage={isImage}, hasChunks={hasChunks}");

            // Chunk çıkmadıysa → dosyayı ham olarak sakla, model direkt okuyacak
            if (!hasChunks)
            {
                document.ImageData = fileBytes;
                document.ImageMimeType = isImage && mimeType != null ? mimeType : file.ContentType;
            }

            await _vectorStore.SaveChunksAsync(document, cancellationToken);

            return Ok(new { document.Id, document.FileName, ChunkCount = document.Chunks?.Count ?? 0 });
        }
    }
}
