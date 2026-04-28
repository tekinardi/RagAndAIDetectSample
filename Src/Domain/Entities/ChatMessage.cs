using System;
using MyAiChatApp.Domain.Common;

namespace MyAiChatApp.Domain.Entities
{
    public class ChatMessage : BaseEntity
    {
        public string Role { get; set; } = string.Empty; // "user", "assistant", "system"
        public string Content { get; set; } = string.Empty;
        public string? SessionId { get; set; }
    }
}
