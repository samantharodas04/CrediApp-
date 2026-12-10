
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using System.Threading;
namespace CreditosApi.Services
{
    public class EmailService
    {
        private readonly IConfiguration _configuration;

        public EmailService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task EnviarCodigoAsync(
            string destinatario,
            string codigo)
        {
            var servidor = _configuration["EmailSettings:SmtpServer"];
            var puerto = _configuration.GetValue<int>(
                "EmailSettings:Port");
            var correo = _configuration["EmailSettings:SenderEmail"];
            var nombre = _configuration["EmailSettings:SenderName"];
            var password = _configuration["EmailSettings:Password"];

            if (string.IsNullOrWhiteSpace(servidor) ||
                string.IsNullOrWhiteSpace(correo) ||
                string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException(
                    "La configuración de correo está incompleta.");
            }

            var mensaje = new MimeMessage();

            mensaje.From.Add(new MailboxAddress(
                nombre ?? "CrediApp",
                correo));

            mensaje.To.Add(MailboxAddress.Parse(destinatario));

            mensaje.Subject = "Código de verificación - CrediApp";

            mensaje.Body = new TextPart("plain")
            {
                Text = $"""
                Hola,

                Tu código de verificación de CrediApp es:

                {codigo}

                Este código caduca en 5 minutos.

                Si no solicitaste este código, puedes ignorar este correo.

                CrediApp
                """
            };

            using var cliente = new MailKit.Net.Smtp.SmtpClient();

            await cliente.ConnectAsync(
                servidor,
                puerto,
                SecureSocketOptions.StartTls);

            await cliente.AuthenticateAsync(correo, password);

            await cliente.SendAsync(mensaje, CancellationToken.None);

            await cliente.DisconnectAsync(true);
        }
    }
}
