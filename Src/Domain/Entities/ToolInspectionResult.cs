using MyAiChatApp.Domain.Common;

namespace MyAiChatApp.Domain.Entities
{
    public class ToolInspectionResult : BaseEntity
    {
        public string FileName { get; set; } = string.Empty;
        public string MimeType { get; set; } = string.Empty;
        public string AnalysisResult { get; set; } = string.Empty;
        public string SessionId { get; set; } = string.Empty;
    }
}
