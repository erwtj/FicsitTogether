using System.Security.Cryptography.X509Certificates;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace FicsitTogether.Api.Infrastructure;

internal static class KestrelSetup
{
    private const string CertificateFile = "cert.pem";
    private const string KeyFile = "cert.key";

    public static void Listen(this KestrelServerOptions options, AppSettings settings)
    {
        options.ListenAnyIP(settings.ApiPort, listen =>
        {
            if (!settings.Https) return;

            using var pem = X509Certificate2.CreateFromPemFile(CertificateFile, KeyFile);
            // Windows can't use a private key that comes straight from a PEM file
            var certificate = X509CertificateLoader.LoadPkcs12(pem.Export(X509ContentType.Pkcs12), null);
            var chain = new X509Certificate2Collection();
            chain.ImportFromPemFile(CertificateFile);

            listen.UseHttps(https =>
            {
                https.ServerCertificate = certificate;
                https.ServerCertificateChain = chain;
            });
        });
    }
}
