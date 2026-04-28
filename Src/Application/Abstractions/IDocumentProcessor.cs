using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MyAiChatApp.Domain.Entities;

namespace MyAiChatApp.Application.Abstractions
{
    public interface IDocumentProcessor
    {
        Task<Document> ProcessDocumentAsync(Stream documentStream, string fileName, string contentType, CancellationToken cancellationToken = default);
    }
}
