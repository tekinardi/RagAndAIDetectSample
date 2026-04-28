using Microsoft.AspNetCore.Mvc;
using MyAiChatApp.Application.Abstractions;

namespace MyAiChatApp.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AiDetectorController : ControllerBase
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IAiVisionAnalyzer _visionAnalyzer;
        private readonly string _aiDetectorUrl;

        public AiDetectorController(IHttpClientFactory httpClientFactory, IConfiguration configuration, IAiVisionAnalyzer visionAnalyzer)
        {
            _httpClientFactory = httpClientFactory;
            _visionAnalyzer    = visionAnalyzer;
            _aiDetectorUrl     = (configuration["AiDetectorApi:BaseUrl"] ?? "http://localhost:8001").TrimEnd('/');
        }

        [HttpPost("detect")]
        [RequestSizeLimit(50 * 1024 * 1024)]
        public async Task<IActionResult> Detect(IFormFile file, CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Dosya boş.");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromMinutes(3));

            using var httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            using var content    = new MultipartFormDataContent();
            using var ms         = new MemoryStream();

            await file.CopyToAsync(ms, cts.Token);
            ms.Position = 0;

            using var fileContent = new StreamContent(ms);
            fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(file.ContentType ?? "image/jpeg");
            content.Add(fileContent, "file", file.FileName);

            var response = await httpClient.PostAsync($"{_aiDetectorUrl}/detect", content, cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var err = await response.Content.ReadAsStringAsync(cts.Token);
                return StatusCode((int)response.StatusCode, err);
            }

            var result = await response.Content.ReadAsStringAsync(cts.Token);
            return Content(result, "application/json");
        }

        [HttpPost("analyze")]
        [RequestSizeLimit(50 * 1024 * 1024)]
        public async Task<IActionResult> Analyze(IFormFile file, CancellationToken cancellationToken)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Dosya boş.");

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms, cancellationToken);
            var imageBytes = ms.ToArray();
            var mimeType   = file.ContentType ?? "image/jpeg";

            var analysis = await _visionAnalyzer.AnalyzeAiDetectionAsync(imageBytes, mimeType, cancellationToken);
            return Ok(new { analysis });
        }

        [HttpGet("health")]
        public async Task<IActionResult> Health(CancellationToken cancellationToken)
        {
            using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            try
            {
                var response = await httpClient.GetAsync($"{_aiDetectorUrl}/health", cancellationToken);
                var body     = await response.Content.ReadAsStringAsync(cancellationToken);
                return Content(body, "application/json");
            }
            catch (Exception ex)
            {
                return StatusCode(503, new { status = "unavailable", error = ex.Message });
            }
        }
    }
}
