using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MyAiChatApp.Application.Abstractions
{
    public interface IAiAgent
    {
        Task<string> GetResponseAsync(string message, string? sessionId = null, CancellationToken cancellationToken = default);
        Task<string> GetResponseWithRagAsync(string message, string? sessionId, Guid documentId, CancellationToken cancellationToken = default);
        IAsyncEnumerable<string> StreamResponseAsync(string message, string? sessionId = null, CancellationToken cancellationToken = default);
        Task<string> DescribeImageAsync(byte[] imageBytes, string mimeType, CancellationToken cancellationToken = default);
    }
}
