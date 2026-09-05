using System.Text.Json;
using System.Text.Json.Serialization;

namespace RentalSys.Services
{
    public interface ICaptchaService
    {
        bool UseHCaptcha { get; }
        string? SiteKey { get; }
        string GenerateChallenge(HttpContext httpContext);
        Task<bool> ValidateAsync(HttpContext httpContext, string? hCaptchaResponse, string? mathAnswer);
    }

    public class HCaptchaService : ICaptchaService
    {
        private const string SessionKeyQuestion = "CaptchaQuestion";
        private const string SessionKeyAnswer = "CaptchaAnswer";
        private const string VerifyUrl = "https://hcaptcha.com/siteverify";

        private static readonly string[] MathOperators = { "+", "-", "*" };
        private static readonly Random _random = new();

        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;

        public HCaptchaService(IConfiguration configuration, IHttpClientFactory httpClientFactory)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
        }

        public bool UseHCaptcha =>
            !string.IsNullOrWhiteSpace(_configuration["HCaptcha:SiteKey"]) &&
            !string.IsNullOrWhiteSpace(_configuration["HCaptcha:SecretKey"]);

        public string? SiteKey => _configuration["HCaptcha:SiteKey"];

        public string GenerateChallenge(HttpContext httpContext)
        {
            if (UseHCaptcha)
                return string.Empty;

            int a = _random.Next(1, 20);
            int b = _random.Next(1, 20);
            string op = MathOperators[_random.Next(0, MathOperators.Length)];

            int answer = op switch
            {
                "+" => a + b,
                "-" => a - b,
                "*" => a * b,
                _ => a + b
            };

            httpContext.Session.SetString(SessionKeyQuestion, $"{a} {op} {b}");
            httpContext.Session.SetString(SessionKeyAnswer, answer.ToString());

            return $"{a} {op} {b} = ?";
        }

        public async Task<bool> ValidateAsync(HttpContext httpContext, string? hCaptchaResponse, string? mathAnswer)
        {
            if (UseHCaptcha)
                return await VerifyHCaptchaAsync(hCaptchaResponse, httpContext.Connection.RemoteIpAddress?.ToString());

            var correctAnswer = httpContext.Session.GetString(SessionKeyAnswer);
            if (string.IsNullOrEmpty(correctAnswer)) return false;

            httpContext.Session.Remove(SessionKeyAnswer);
            httpContext.Session.Remove(SessionKeyQuestion);

            return string.Equals(mathAnswer?.Trim(), correctAnswer, StringComparison.OrdinalIgnoreCase);
        }

        private async Task<bool> VerifyHCaptchaAsync(string? responseToken, string? remoteIp)
        {
            if (string.IsNullOrWhiteSpace(responseToken))
                return false;

            var secretKey = _configuration["HCaptcha:SecretKey"];

            using var client = _httpClientFactory.CreateClient();
            using var content = new FormUrlEncodedContent(new[]
            {
                new KeyValuePair<string, string>("secret", secretKey ?? ""),
                new KeyValuePair<string, string>("response", responseToken),
                new KeyValuePair<string, string>("remoteip", remoteIp ?? "")
            });

            using var response = await client.PostAsync(VerifyUrl, content);
            if (!response.IsSuccessStatusCode)
                return false;

            var json = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<HCaptchaResponse>(json);

            return result?.Success == true;
        }

        private class HCaptchaResponse
        {
            [JsonPropertyName("success")]
            public bool Success { get; set; }

            [JsonPropertyName("error-codes")]
            public List<string>? ErrorCodes { get; set; }
        }
    }
}