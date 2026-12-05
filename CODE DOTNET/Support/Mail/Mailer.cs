
using Microsoft.Extensions.Logging;

namespace TruckLink.Support.Mail;





public class Mailer
{
    private readonly ILogger<Mailer> _log;
    public Mailer(ILogger<Mailer> log) => _log = log;

    public void Raw(string text, string to, string subject) =>
        _log.LogInformation("MAIL to={To} subject={Subject}\n{Body}", to, subject, text);
}
