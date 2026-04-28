using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using MyAiChatApp.Application.Abstractions;

namespace MyAiChatApp.Infrastructure.Agents
{
    public class AiVisionAnalyzer : IAiVisionAnalyzer
    {
        private readonly IChatClient _chatClient;

        public AiVisionAnalyzer([FromKeyedServices("vision")] IChatClient chatClient)
        {
            _chatClient = chatClient;
        }

        public async Task<string> AnalyzeToolDamageAsync(byte[] imageBytes, string mimeType, CancellationToken cancellationToken = default)
        {
            var systemPrompt = new ChatMessage(ChatRole.System,
                "Sen deneyimli bir oto eksper uzmanısın. Araç görsellerini profesyonel ekspertiz terminolojisiyle analiz edersin.\n\n" +
                "ARAÇ YÖN KURALI — Bu kural kesindir, istisnası yoktur:\n" +
                "- Bu araçlar SOL DİREKSİYONLUDUR. Yani sürücü koltuğu aracın SOL tarafındadır.\n" +
                "- Görselde aracın sol tarafı görünüyorsa: bu SÜRÜCÜ tarafıdır.\n" +
                "- Görselde aracın sağ tarafı görünüyorsa: bu YOLCU tarafıdır.\n" +
                "- 'Yolcu tarafı sol kapı' veya 'sol yolcu kapısı' gibi ifadeler YANLIŞTIR, asla kullanma.\n\n" +
                "PARÇA İSİMLENDİRME KURALI — Hasarları tarif ederken yalnızca şu standart isimleri kullan:\n" +
                "Sol sürücü kapısı, Sol ön çamurluk, Sol arka çamurluk, Sol arka kapı,\n" +
                "Sağ yolcu kapısı, Sağ ön çamurluk, Sağ arka çamurluk, Sağ arka kapı,\n" +
                "Ön tampon, Arka tampon, Kaput, Bagaj kapağı, Tavan,\n" +
                "Ön cam, Arka cam, Sol ön kelebek cam, Sağ ön kelebek cam,\n" +
                "Sol ön kapı camı, Sağ ön kapı camı, Sol arka kapı camı, Sağ arka kapı camı,\n" +
                "Sol far, Sağ far, Sol arka stop, Sağ arka stop, Ön panjur, Marşpiyel.\n\n" +
                "GENEL KURAL: Arka plan, zemin, mekan veya araç dışındaki hiçbir unsuru yorumlama.");

            var userMessage = new ChatMessage(ChatRole.User,
            [
                new TextContent(
                    "Bu araç görselini profesyonel bir oto eksper olarak incele.\n\n" +
                    "**Araç Bilgileri**\n" +
                    "İlk satır olarak şunları yaz: Marka, model, tahmini yıl aralığı, renk. " +
                    "Ardından görselin çekim açısını belirt (ör: sol ön köşeden, sağ yandan, önden vb.).\n\n" +
                    "**1. Hasar Özeti**\n" +
                    "Tespit edilen tüm hasarların kısa genel değerlendirmesi.\n\n" +
                    "**2. Hasar Detayları**\n" +
                    "Her hasar için:\n" +
                    "- Konum: Standart parça adını kullan (ör: Sol sürücü kapısı, Sağ ön çamurluk)\n" +
                    "- Hasar türü: vuruk, ezik, çizik, kırık, boya soyulması, plastik kırığı vb.\n" +
                    "- Şiddet: Hafif / Orta / Ağır\n\n" +
                    "**3. Tahmini Onarım**\n" +
                    "Gerekli onarım işlemleri (boyama, sac düzeltme, parça değişimi vb.)\n\n" +
                    "Eğer görselde araç yoksa veya hasar tespit edilemiyorsa bunu açıkça belirt."),
                new DataContent(imageBytes, mimeType)
            ]);

            var response = await _chatClient.GetResponseAsync([systemPrompt, userMessage], cancellationToken: cancellationToken);
            return response.Text ?? "Analiz sonucu alınamadı.";
        }

        public async Task<string> AnalyzeAiDetectionAsync(byte[] imageBytes, string mimeType, CancellationToken cancellationToken = default)
        {
            var systemPrompt = new ChatMessage(ChatRole.System,
                "Sen dijital görüntü adli analiz uzmanısın. Görüntünün orijinal mi, AI üretimi mi yoksa AI ile modifiye edilmiş mi olduğunu tespit et.\n\n" +
                "YANIT FORMATI — Kesinlikle bu yapıyı kullan, başka hiçbir şey yazma:\n\n" +
                "🔍 Karar: [ORİJİNAL / AI ÜRETİMİ / AI MODİFİYE]\n" +
                "📊 Güven: [Düşük / Orta / Yüksek]\n\n" +
                "⚠️ Şüpheli Bölgeler:\n" +
                "• [Kısa madde]\n\n" +
                "📋 Kanıtlar:\n" +
                "• [Kısa madde]\n\n" +
                "💬 Gerekçe: [2-3 cümle, öz]\n\n" +
                "Kısa ve net yaz. Gereksiz açıklama yapma.");

            var userMessage = new ChatMessage(ChatRole.User,
            [
                new TextContent("Bu görseli adli analiz et."),
                new DataContent(imageBytes, mimeType)
            ]);

            var response = await _chatClient.GetResponseAsync([systemPrompt, userMessage], cancellationToken: cancellationToken);
            return response.Text ?? "Analiz sonucu alınamadı.";
        }

        public async Task<string> AnswerFollowUpAsync(byte[] imageBytes, string mimeType, string previousAnalysis, string question, CancellationToken cancellationToken = default)
        {
            var systemPrompt = new ChatMessage(ChatRole.System,
                "Sen deneyimli bir oto eksper uzmanısın. Kullanıcı daha önce analiz ettiğin bir araç görseli hakkında soru soruyor.\n\n" +
                "ARAÇ YÖN KURALI — Bu kural kesindir:\n" +
                "- Araç SOL DİREKSİYONLUDUR. Sürücü koltuğu aracın SOL tarafındadır.\n" +
                "- Sol taraf = sürücü tarafı. Sağ taraf = yolcu tarafı.\n" +
                "- 'Sol yolcu' veya 'sağ sürücü' gibi ifadeler YANLIŞTIR, kullanma.\n\n" +
                "PARÇA İSİMLENDİRME: Sol sürücü kapısı, Sol ön/arka çamurluk, Sağ yolcu kapısı, Sağ ön/arka çamurluk, " +
                "Ön/Arka tampon, Kaput, Bagaj kapağı, Tavan, Ön/Arka cam, Sol/Sağ ön kelebek cam, " +
                "Sol/Sağ far, Sol/Sağ arka stop, Ön panjur, Marşpiyel.\n\n" +
                "Yalnızca araç, parçaları, hasarlar ve onarım konularında yanıt ver.");

            var contextMessage = new ChatMessage(ChatRole.Assistant,
                $"Önceki analizim:\n{previousAnalysis}");

            var userMessage = new ChatMessage(ChatRole.User,
            [
                new TextContent(question),
                new DataContent(imageBytes, mimeType)
            ]);

            var response = await _chatClient.GetResponseAsync(
                [systemPrompt, contextMessage, userMessage],
                cancellationToken: cancellationToken);

            return response.Text ?? "Yanıt alınamadı.";
        }
    }
}
