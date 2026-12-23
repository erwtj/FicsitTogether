using System.Net;
using FicsitTogether.Api.Infrastructure;

namespace FicsitTogether.UnitTests.Api;

public class TrustedProxiesTests
{
    [TestCase(null)]
    [TestCase("")]
    [TestCase("false")]
    [TestCase("0")]
    public void Nothing_is_trusted_by_default(string? value) => TrustedProxies.Parse(value).ShouldBeNull();

    [Test]
    public void A_number_limits_how_many_proxies_are_trusted()
    {
        var options = TrustedProxies.Parse("2").ShouldNotBeNull();

        options.ForwardLimit.ShouldBe(2);
        options.KnownProxies.ShouldBeEmpty();
        options.KnownIPNetworks.ShouldBeEmpty();
    }

    [Test]
    public void True_trusts_every_proxy() => TrustedProxies.Parse("true").ShouldNotBeNull().ForwardLimit.ShouldBeNull();

    [Test]
    public void Addresses_subnets_and_names_can_be_combined()
    {
        var options = TrustedProxies.Parse("loopback, 10.1.0.0/16, 1.2.3.4").ShouldNotBeNull();

        options.KnownIPNetworks.ShouldBe([IPNetwork.Parse("127.0.0.0/8"), IPNetwork.Parse("::1/128"), IPNetwork.Parse("10.1.0.0/16")]);
        options.KnownProxies.ShouldBe([IPAddress.Parse("1.2.3.4")]);
    }
}
