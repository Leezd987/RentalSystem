namespace RentalSys.Services
{
    public interface ICaptchaService
    {
        string GenerateChallenge(HttpContext httpContext);
        bool ValidateAnswer(HttpContext httpContext, string answer);
    }

    public class MathCaptchaService : ICaptchaService
    {
        private const string SessionKeyQuestion = "CaptchaQuestion";
        private const string SessionKeyAnswer = "CaptchaAnswer";

        private static readonly string[] Operators = { "+", "-", "*" };
        private static readonly Random _random = new();

        public string GenerateChallenge(HttpContext httpContext)
        {
            int a = _random.Next(1, 20);
            int b = _random.Next(1, 20);
            string op = Operators[_random.Next(0, Operators.Length)];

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

        public bool ValidateAnswer(HttpContext httpContext, string answer)
        {
            var correctAnswer = httpContext.Session.GetString(SessionKeyAnswer);
            if (string.IsNullOrEmpty(correctAnswer)) return false;

            httpContext.Session.Remove(SessionKeyAnswer);
            httpContext.Session.Remove(SessionKeyQuestion);

            return string.Equals(answer?.Trim(), correctAnswer, StringComparison.OrdinalIgnoreCase);
        }
    }
}
