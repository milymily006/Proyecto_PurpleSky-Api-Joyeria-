using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace api_joyeria.Data.Service
{
    public class WatsonService
    {
        private readonly IConfiguration _config;
        private readonly HttpClient _httpClient;

        public WatsonService(IConfiguration config, HttpClient httpClient)
        {
            _config = config;
            _httpClient = httpClient;
        }

        public async Task<string> SendMessageAsync(string message)
        {
            var assistantId = _config["Watson:AssistantId"];
            var apiKey = _config["Watson:ApiKey"];
            var url = _config["Watson:Url"];

            // Crear sesión
            var sessionRequest = new HttpRequestMessage(HttpMethod.Post,
                $"{url}/v2/assistants/{assistantId}/sessions?version=2023-06-15");

            sessionRequest.Headers.Authorization =
                new AuthenticationHeaderValue("Basic",
                    Convert.ToBase64String(
                        Encoding.ASCII.GetBytes($"apikey:{apiKey}")));

            var sessionResponse = await _httpClient.SendAsync(sessionRequest);
            var sessionContent = await sessionResponse.Content.ReadAsStringAsync();

            using var sessionJson = JsonDocument.Parse(sessionContent);
            var sessionId = sessionJson.RootElement
                .GetProperty("session_id")
                .GetString();

            // Enviar mensaje
            var messageBody = new
            {
                input = new { text = message }
            };

            var messageRequest = new HttpRequestMessage(HttpMethod.Post,
                $"{url}/v2/assistants/{assistantId}/sessions/{sessionId}/message?version=2023-06-15");

            messageRequest.Headers.Authorization =
                new AuthenticationHeaderValue("Basic",
                    Convert.ToBase64String(
                        Encoding.ASCII.GetBytes($"apikey:{apiKey}")));

            messageRequest.Content = new StringContent(
                JsonSerializer.Serialize(messageBody),
                Encoding.UTF8,
                "application/json");

            var messageResponse = await _httpClient.SendAsync(messageRequest);
            var messageContent = await messageResponse.Content.ReadAsStringAsync();

            using var messageJson = JsonDocument.Parse(messageContent);

            return messageJson.RootElement
                .GetProperty("output")
                .GetProperty("generic")[0]
                .GetProperty("text")
                .GetString() ?? "Sin respuesta.";
        }
    }
}