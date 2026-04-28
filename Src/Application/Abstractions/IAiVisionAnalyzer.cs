using System.Threading;
using System.Threading.Tasks;

namespace MyAiChatApp.Application.Abstractions
{
    public interface IAiVisionAnalyzer
    {
        Task<string> AnalyzeToolDamageAsync(byte[] imageBytes, string mimeType, CancellationToken cancellationToken = default);
        Task<string> AnswerFollowUpAsync(byte[] imageBytes, string mimeType, string previousAnalysis, string question, CancellationToken cancellationToken = default);
        Task<string> AnalyzeAiDetectionAsync(byte[] imageBytes, string mimeType, CancellationToken cancellationToken = default);
    }
}
