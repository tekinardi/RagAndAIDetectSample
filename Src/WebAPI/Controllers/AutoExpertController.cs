using Microsoft.AspNetCore.Mvc;
using MyAiChatApp.Application.Abstractions;

namespace MyAiChatApp.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AutoExpertController : ControllerBase
    {
        private readonly IAiVisionAnalyzer _visionAnalyzer;

        private static readonly HashSet<string> AllowedExtensions = new()
        {
            ".jpg", ".jpeg", ".png", ".webp", ".bmp"
        };

        public AutoExpertController(IAiVisionAnalyzer visionAnalyzer)
        {
            _visionAnalyzer = visionAnalyzer;
        }

        [HttpPost("analyze")]
        public async Task<IActionResult> Analyze(IFormFile file, CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Dosya boş.");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                return BadRequest("Sadece resim dosyaları desteklenmektedir.");

            var mimeType = ext switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png"            => "image/png",
                ".webp"           => "image/webp",
                ".bmp"            => "image/bmp",
                _                 => "image/jpeg"
            };

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, cancellationToken);
            var imageBytes = ms.ToArray();

            var result = await _visionAnalyzer.AnalyzeToolDamageAsync(imageBytes, mimeType, cancellationToken);

            return Ok(new { FileName = file.FileName, Analysis = result });
        }

        [HttpPost("followup")]
        public async Task<IActionResult> FollowUp([FromBody] FollowUpRequest request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.Question))
                return BadRequest("Soru boş.");
            if (request.ImageBytes == null || request.ImageBytes.Length == 0)
                return BadRequest("Görsel verisi eksik.");

            var answer = await _visionAnalyzer.AnswerFollowUpAsync(
                request.ImageBytes, request.MimeType, request.PreviousAnalysis, request.Question, cancellationToken);

            return Ok(new { Answer = answer });
        }
    }

    public record FollowUpRequest(byte[] ImageBytes, string MimeType, string PreviousAnalysis, string Question);
}
