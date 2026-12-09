using System;
using System.Linq;
using DiscuzAssistant.Helpers;
using Windows.Data.Json;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.Core;

namespace DiscuzAssistant.Services
{
    internal sealed class DiscourseAuthorization
    {
        private readonly CryptographicKey _pair;
        private readonly string _nonce;
        public Uri RequestUri { get; private set; }

        public DiscourseAuthorization(string site)
        {
            if (new Uri(site).Scheme != "https") throw new InvalidOperationException(Strings.Get("HttpsRequired"));
            var rsa = AsymmetricKeyAlgorithmProvider.OpenAlgorithm(AsymmetricAlgorithmNames.RsaPkcs1);
            _pair = rsa.CreateKeyPair(2048);
            _nonce = Guid.NewGuid().ToString("N");
            var publicKey = CryptographicBuffer.EncodeToBase64String(_pair.ExportPublicKey(CryptographicPublicKeyBlobType.X509SubjectPublicKeyInfo));
            var pem = "-----BEGIN PUBLIC KEY-----\n" + string.Join("\n",
                Enumerable.Range(0, (publicKey.Length + 63) / 64).Select(i => publicKey.Substring(i * 64, Math.Min(64, publicKey.Length - i * 64)))) +
                "\n-----END PUBLIC KEY-----";
            var setting = "discourse_client_" + ForumStore.KeyFor(site);
            var client = AppData.Settings.Values[setting] as string ?? Guid.NewGuid().ToString("N");
            AppData.Settings.Values[setting] = client;
            RequestUri = new Uri(site + "/user-api-key/new?scopes=read,write,session_info&client_id=" + client +
                "&nonce=" + _nonce + "&application_name=" + Uri.EscapeDataString(Strings.Get("ApplicationName")) +
                "&public_key=" + Uri.EscapeDataString(pem));
        }

        public string ReadResponse(string payload)
        {
            try
            {
                var data = CryptographicBuffer.DecodeFromBase64String(string.Concat(payload.Where(c => !char.IsWhiteSpace(c))));
                var clear = CryptographicEngine.Decrypt(_pair, data, null);
                var response = JsonObject.Parse(CryptographicBuffer.ConvertBinaryToString(BinaryStringEncoding.Utf8, clear));
                if (response.Str("nonce") == _nonce && response.Str("key").Length > 0) return response.Str("key");
            }
            catch (Exception) { }
            throw new InvalidOperationException(Strings.Get("InvalidPayload"));
        }
    }
}
