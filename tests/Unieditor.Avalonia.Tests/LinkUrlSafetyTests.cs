using System.Net;
using Unieditor.Avalonia.Services;
using Xunit;

namespace Unieditor.Avalonia.Tests;

public sealed class LinkUrlSafetyTests
{
    [Theory]
    [InlineData("https://example.com")]
    [InlineData("http://example.com/path?x=1#fragment")]
    [InlineData("https://www.example.com:8443/file")]
    [InlineData("https://8.8.8.8/")]
    [InlineData("http://93.184.216.34/")]
    [InlineData("https://[2606:4700:4700::1111]/")]
    [InlineData("http://sub.example.org")]
    public void AcceptsPublicHttpAndHttpsUrls(string url)
    {
        Assert.True(LinkMetadataService.IsSafePublicUrl(url, out var uri));
        Assert.NotNull(uri);
        Assert.True(uri!.Scheme is "http" or "https");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("/relative/path")]
    [InlineData("http://")]
    [InlineData("http://[")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///tmp/file")]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/plain,hello")]
    [InlineData("mailto:someone@example.com")]
    [InlineData("http://localhost/")]
    [InlineData("http://localhost:8080/path")]
    [InlineData("http://LOCALHOST./")]
    [InlineData("https://app.localhost/")]
    [InlineData("http://localhost.localdomain/")]
    [InlineData("http://ip6-localhost/")]
    [InlineData("http://127.0.0.1/")]
    [InlineData("http://127.1.2.3/")]
    [InlineData("http://10.0.0.1/")]
    [InlineData("http://10.255.255.255/")]
    [InlineData("http://100.64.0.1/")]
    [InlineData("http://100.127.255.254/")]
    [InlineData("http://169.254.1.1/")]
    [InlineData("http://172.16.0.1/")]
    [InlineData("http://172.31.255.255/")]
    [InlineData("http://192.0.0.1/")]
    [InlineData("http://192.0.2.1/")]
    [InlineData("http://192.168.0.1/")]
    [InlineData("http://198.18.0.1/")]
    [InlineData("http://198.51.100.1/")]
    [InlineData("http://203.0.113.1/")]
    [InlineData("http://224.0.0.1/")]
    [InlineData("http://239.255.255.255/")]
    [InlineData("http://240.0.0.1/")]
    [InlineData("http://255.255.255.255/")]
    [InlineData("http://0.0.0.0/")]
    [InlineData("http://user:pass@example.com/")]
    [InlineData("http://user@example.com/")]
    [InlineData("http://@example.com/")]
    [InlineData("http://[::1]/")]
    [InlineData("http://[::]/")]
    [InlineData("http://[::ffff:127.0.0.1]/")]
    [InlineData("http://[::ffff:10.0.0.1]/")]
    [InlineData("http://[::ffff:192.168.1.1]/")]
    [InlineData("http://[fe80::1]/")]
    [InlineData("http://[fc00::1]/")]
    [InlineData("http://[fd00::1]/")]
    [InlineData("http://[ff02::1]/")]
    [InlineData("http://[2001:db8::1]/")]
    [InlineData("http://[2002:7f00:1::]/")]
    [InlineData("http://[64:ff9b::7f00:1]/")]
    [InlineData("http://example.com\\@evil.com/")]
    public void RejectsUnsafeOrMalformedUrls(string? url)
    {
        Assert.False(LinkMetadataService.IsSafePublicUrl(url, out var uri));
        Assert.Null(uri);
    }

    [Theory]
    [InlineData("93.184.216.34", true)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    [InlineData("::ffff:8.8.8.8", true)]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.1.2.3", false)]
    [InlineData("172.20.0.1", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("169.254.0.1", false)]
    [InlineData("100.100.1.1", false)]
    [InlineData("224.0.0.1", false)]
    [InlineData("0.0.0.0", false)]
    [InlineData("::1", false)]
    [InlineData("::", false)]
    [InlineData("fe80::1", false)]
    [InlineData("fd00::1", false)]
    [InlineData("ff02::1", false)]
    [InlineData("::ffff:10.0.0.1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    public void ClassifiesAddresses(string addressText, bool expected)
    {
        Assert.Equal(expected, LinkMetadataService.IsSafePublicAddress(IPAddress.Parse(addressText)));
        Assert.False(LinkMetadataService.IsSafePublicAddress(null));
    }
}
