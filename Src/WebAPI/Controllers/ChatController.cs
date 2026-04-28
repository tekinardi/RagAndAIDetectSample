using Microsoft.AspNetCore.Mvc;
using MyAiChatApp.Application.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace MyAiChatApp.WebAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ChatController : ControllerBase
    {
        private readonly IAiAgent _agent;

        public ChatController(IAiAgent agent)
        {
            _agent = agent;
        }

        [HttpPost("ask")]
        public async Task<IActionResult> Ask([FromBody] ChatRequest request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrEmpty(request.Message)) return BadRequest("Message is empty.");

            var response = await _agent.GetResponseWithRagAsync(request.Message, request.SessionId, request.DocumentId, cancellationToken);

            return Ok(new { Response = response, request.SessionId });
        }

        [HttpPost("stream")]
        public async Task Stream([FromBody] ChatRequest request, CancellationToken cancellationToken)
        {
            Response.ContentType = "text/event-stream";

            await foreach (var content in _agent.StreamResponseAsync(request.Message, request.SessionId, cancellationToken))
            {
                await Response.WriteAsync($"data: {content}\n\n", cancellationToken);
                await Response.Body.FlushAsync(cancellationToken);
            }
        }
    }

    public record ChatRequest(string Message, string? SessionId, Guid DocumentId);
}
