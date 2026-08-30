using Twilio;
using Twilio.Rest.Api.V2010.Account;
using Twilio.Types;

namespace RentalSys.Services
{
    /// <summary>
    /// Sends SMS via Twilio. Requires Twilio:AccountSid, Twilio:AuthToken and
    /// Twilio:FromPhoneNumber in configuration. If not configured, SMS sends
    /// are skipped (logged, not thrown).
    /// </summary>
    public class SmsService : ISmsService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<SmsService> _logger;
        private bool _initialized;

        public SmsService(IConfiguration configuration, ILogger<SmsService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SendSmsAsync(string toPhoneNumber, string message)
        {
            var accountSid = _configuration["Twilio:AccountSid"];
            var authToken = _configuration["Twilio:AuthToken"];
            var fromNumber = _configuration["Twilio:FromPhoneNumber"];

            if (string.IsNullOrWhiteSpace(accountSid) || string.IsNullOrWhiteSpace(authToken) || string.IsNullOrWhiteSpace(fromNumber))
            {
                _logger.LogWarning("Twilio is not configured. Skipping SMS to {ToPhoneNumber}.", toPhoneNumber);
                return;
            }

            if (!_initialized)
            {
                TwilioClient.Init(accountSid, authToken);
                _initialized = true;
            }

            try
            {
                await MessageResource.CreateAsync(
                    body: message,
                    from: new PhoneNumber(fromNumber),
                    to: new PhoneNumber(toPhoneNumber));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send SMS to {ToPhoneNumber}", toPhoneNumber);
            }
        }
    }
}
