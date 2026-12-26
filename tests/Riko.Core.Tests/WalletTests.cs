using Riko.Core;
using Xunit;

namespace Riko.Core.Tests;

public class WalletTests
{
    [Fact]
    public void One_seed_a_minute_up_to_200_a_day()
    {
        var wallet = new WalletData();
        DateTime day = new(2026, 12, 26);
        for (int i = 0; i < 500; i++) wallet.Minute(day.AddMinutes(i));
        Assert.Equal(200, wallet.Seeds);
        Assert.True(wallet.Minute(day.AddDays(1)));
        Assert.Equal(201, wallet.Seeds);
        Assert.Equal(1, wallet.Today(day.AddDays(1)));
        Assert.Equal(0, wallet.Today(day.AddDays(2)));
    }

    [Fact]
    public void A_code_works_once()
    {
        string code = PromoCodes.Fingerprint("RIKO-TEST-TEST-TEST-TEST")!;
        var real = new Dictionary<string, int> { [code] = 250 };
        var wallet = new WalletData();
        Assert.Equal(CodeResult.Yes, PromoCodes.Use(code, wallet, real, out int seeds));
        Assert.Equal(250, seeds);
        Assert.Equal(CodeResult.AlreadyUsed, PromoCodes.Use(code, wallet, real, out seeds));
        Assert.Equal(0, seeds);
        Assert.Equal(250, wallet.Seeds);
    }

    [Theory]
    [InlineData("RIKO-TEST-TEST-TEST-TEST")]
    [InlineData("riko test test test test")]
    [InlineData("  test-TEST-test-test ")]
    public void Typing_a_code_is_forgiving(string typed) => Assert.Equal("TESTTESTTESTTEST", PromoCodes.Clean(typed));

    [Theory]
    [InlineData("")]
    [InlineData("RIKO")]
    [InlineData("RIKO-TEST-TEST")]
    [InlineData("RIKO-AAAA-AAAA-AAAA-AAAA")]
    public void Anything_else_is_not_a_code(string typed) =>
        Assert.Equal(CodeResult.NotACode, PromoCodes.Use(PromoCodes.Fingerprint(typed), new WalletData(), out _));

    [Fact]
    public void The_fingerprint_is_the_standard_one() => Assert.Equal(
        Convert.ToHexString(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2("TESTTESTTESTTEST"u8, "Riko promo codes"u8, 100_000, System.Security.Cryptography.HashAlgorithmName.SHA256, 16)).ToLowerInvariant(),
        PromoCodes.Fingerprint("RIKO-TEST-TEST-TEST-TEST"));

    [Fact]
    public void There_are_a_hundred_codes_and_a_treasure() => Assert.Equal((101, 70 * 250 + 25 * 1000 + 5 * 5000 + 100_000), PromoCodes.All);
}
