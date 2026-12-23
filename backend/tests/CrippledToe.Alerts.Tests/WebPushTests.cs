using System.Buffers.Text;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using CrippledToe.Alerts.Push;
using CrippledToe.Core.Storage;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CrippledToe.Alerts.Tests;

public sealed class WebPushTests : IDisposable
{
    private const string Endpoint = "https://web.push.apple.com/QOq2xYz";
    private static readonly PushMessage Message = new("BTC is above €90,000", "BTC is now €90,010.", new Dictionary<string, string> { ["alertId"] = "1" });

    private readonly IValueStore _storage = TestStorage.TempDirectory();
    private readonly EphemeralDataProtectionProvider _protection = new();
    private readonly FakePushService _pushService = new();
    private readonly ECDiffieHellman _browserKey = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
    private readonly byte[] _browserSecret = RandomNumberGenerator.GetBytes(16);
    private readonly DeviceRegistry _devices;

    public WebPushTests() => _devices = new DeviceRegistry(_storage, TimeProvider.System);

    public void Dispose()
    {
        _browserKey.Dispose();
        _pushService.Dispose();
    }

    [Fact]
    public async Task A_web_app_gets_a_signed_message_only_its_browser_can_read()
    {
        Register(Endpoint);
        _devices.Register(new DeviceRegistration("fcm-token", "android"));

        await Sender().SendAsync(Message);

        var request = Assert.Single(_pushService.Requests);
        Assert.Equal(Endpoint, request.Url);
        Assert.Equal("high", request.Urgency);
        Assert.Contains(new WebPushKeys(_protection, _storage).PublicKey, request.Authorization, StringComparison.Ordinal);
        Assert.Contains("https://toe.example", Decode(request.Authorization.Split('.')[1]), StringComparison.Ordinal);
        Assert.Equal(
            """{"title":"BTC is above \u20AC90,000","body":"BTC is now \u20AC90,010.","data":{"alertId":"1"}}""",
            Decrypt(request.Body));
    }

    [Theory]
    [InlineData(HttpStatusCode.Gone, 0)]
    [InlineData(HttpStatusCode.NotFound, 0)]
    [InlineData(HttpStatusCode.Forbidden, 1)]
    [InlineData(HttpStatusCode.TooManyRequests, 1)]
    public async Task Only_a_web_app_that_is_gone_is_forgotten(HttpStatusCode answer, int left)
    {
        Register(Endpoint);
        _pushService.Answer = answer;

        await Sender().SendAsync(Message);

        Assert.Equal(left, _devices.All().Count);
    }

    [Fact]
    public async Task An_unreachable_push_service_does_not_keep_the_alert_from_the_next_device()
    {
        Register(Endpoint);
        Register("https://fcm.googleapis.com/fcm/send/abc"); // newest, so sent first
        _pushService.IsUnreachable = url => url.Contains("googleapis", StringComparison.Ordinal);

        await Sender().SendAsync(Message);

        Assert.Equal(Endpoint, Assert.Single(_pushService.Requests).Url);
        Assert.Equal(2, _devices.All().Count);
    }

    [Theory]
    [InlineData("https://web.push.apple.com/a")]
    [InlineData("https://fcm.googleapis.com/fcm/send/a")]
    [InlineData("https://jmt17.google.com/fcm/send/a")]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/a")]
    [InlineData("https://wns2-par02p.notify.windows.com/w/?token=a")]
    public void Every_big_browser_can_register(string endpoint)
    {
        Register(endpoint);

        Assert.Equal(endpoint, Assert.Single(_devices.All()).Token);
    }

    [Theory]
    [InlineData("http://web.push.apple.com/a")]
    [InlineData("https://web.push.apple.com:8443/a")]
    [InlineData("https://evilpush.apple.com.example/a")]
    [InlineData("https://notfcm.googleapis.com/a")]
    [InlineData("https://127.0.0.1/a")]
    [InlineData("abc")]
    public void Only_addresses_at_a_real_push_service_are_taken(string endpoint) =>
        Assert.Throws<ArgumentException>(() => Register(endpoint));

    [Theory]
    [InlineData("", "")]
    [InlineData("not base64!", "AAAAAAAAAAAAAAAAAAAAAA")]
    [InlineData("AAAA", "AAAAAAAAAAAAAAAAAAAAAA")]
    public void Broken_browser_keys_are_refused(string publicKey, string secret) =>
        Assert.Throws<ArgumentException>(() => _devices.Register(new DeviceRegistration(Endpoint, "web", new WebPushClientKeys(publicKey, secret))));

    [Fact]
    public void The_key_pair_is_kept_and_its_private_half_is_stored_encrypted()
    {
        var first = new WebPushKeys(_protection, _storage);

        Assert.Equal(first.PublicKey, new WebPushKeys(_protection, _storage).PublicKey);
        Assert.Equal(first.PrivateKey, new WebPushKeys(_protection, _storage).PrivateKey);
        var stored = _storage.Open<WebPushKeys.StoredKeys?>(WebPushKeys.StoreName, () => null).Read()!;
        Assert.DoesNotContain(first.PrivateKey, stored.ProtectedPrivateKey, StringComparison.Ordinal);
    }

    [Fact]
    public void Keys_restored_on_another_machine_are_replaced()
    {
        var old = new WebPushKeys(_protection, _storage).PublicKey;

        Assert.NotEqual(old, new WebPushKeys(new EphemeralDataProtectionProvider(), _storage).PublicKey);
    }

    [Theory]
    [InlineData("localhost;127.0.0.1;crippled-toe.duckdns.org", "https://crippled-toe.duckdns.org")]
    [InlineData("localhost;127.0.0.1;[::1]", null)]
    [InlineData("*", null)]
    [InlineData(null, null)]
    public void The_sender_is_the_backends_public_address(string? allowedHosts, string? expected) =>
        Assert.Equal(expected, ServiceCollectionExtensions.FindSender(allowedHosts));

    private void Register(string endpoint) =>
        _devices.Register(new DeviceRegistration(endpoint, "web", new WebPushClientKeys(
            Base64Url.EncodeToString(PublicPoint(_browserKey)), Base64Url.EncodeToString(_browserSecret))));

    private WebPushSender Sender() => new(
        _pushService, _devices, new WebPushKeys(_protection, _storage),
        Options.Create(new WebPushOptions { Sender = "https://toe.example" }), NullLogger<WebPushSender>.Instance);

    private static byte[] PublicPoint(ECDiffieHellman key)
    {
        var point = key.ExportParameters(false).Q;
        return [0x04, .. point.X!, .. point.Y!];
    }

    private static string Decode(string base64Url) => Encoding.UTF8.GetString(Base64Url.DecodeFromChars(base64Url));

    /// <summary>What the browser does with a message: RFC 8291 key agreement, then RFC 8188 decryption.</summary>
    private string Decrypt(byte[] body)
    {
        var salt = body[..16];
        var serverPoint = body[21..(21 + body[20])];
        var sealedText = body[(21 + body[20])..];
        using var serverKey = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = serverPoint[1..33], Y = serverPoint[33..65] },
        });
        var shared = _browserKey.DeriveRawSecretAgreement(serverKey.PublicKey);
        byte[] info = [.. "WebPush: info\0"u8, .. PublicPoint(_browserKey), .. serverPoint];
        var input = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, _browserSecret, info);
        var key = HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 16, salt, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.DeriveKey(HashAlgorithmName.SHA256, input, 12, salt, "Content-Encoding: nonce\0"u8.ToArray());

        var plain = new byte[sealedText.Length - 16];
        using var aes = new AesGcm(key, 16);
        aes.Decrypt(nonce, sealedText[..^16], sealedText[^16..], plain);
        return Encoding.UTF8.GetString(plain).TrimEnd('\0', '\u0002');
    }

    private sealed record PushRequest(string Url, string Authorization, string Urgency, byte[] Body);

    private sealed class FakePushService : HttpMessageHandler, IHttpClientFactory
    {
        public List<PushRequest> Requests { get; } = [];
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.Created;
        public Func<string, bool> IsUnreachable { get; set; } = _ => false;

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var url = request.RequestUri!.ToString();
            if (IsUnreachable(url)) throw new HttpRequestException("No route to the push service.");
            Requests.Add(new PushRequest(
                url, request.Headers.Authorization!.ToString(), request.Headers.GetValues("Urgency").Single(),
                await request.Content!.ReadAsByteArrayAsync(cancellationToken)));
            return new HttpResponseMessage(Answer) { Content = new StringContent("") };
        }
    }
}
