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
    public void Moving_the_clock_back_and_forth_gives_nothing()
    {
        var wallet = new WalletData();
        DateTime today = new(2026, 12, 27, 10, 0, 0);
        for (int flip = 0; flip < 10; flip++)
            for (int i = 0; i < 130; i++) wallet.Minute(today.AddDays(flip % 2));
        Assert.Equal(330, wallet.Seeds);                       // not even two whole days (before 1.8.1: 1300)
        for (int i = 0; i < 100; i++) wallet.Minute(today.AddDays(1));
        Assert.Equal(330, wallet.Seeds);                       // and when tomorrow really comes, it was used already
        Assert.Equal(200, wallet.Today(today));
        Assert.True(wallet.Minute(today.AddDays(2)));
    }

    /// <summary>An empty battery on the mainboard can make it 2099 for a moment. That must not stop the seeds for years.</summary>
    [Fact]
    public void A_wrong_year_heals_after_a_day_of_running()
    {
        var wallet = new WalletData();
        wallet.Minute(new DateTime(2099, 1, 1));
        DateTime now = new(2026, 12, 27);
        for (int i = 0; i < 24 * 60; i++) wallet.Minute(now.AddMinutes(i));
        Assert.InRange(wallet.Seeds, 200, 202);
        for (int i = 0; i < 300; i++) wallet.Minute(now.AddDays(1).AddMinutes(i));
        Assert.InRange(wallet.Seeds, 400, 402);
        Assert.Equal(200, wallet.Today(now.AddDays(1)));
    }

    [Fact]
    public void Honest_days_give_200_each_also_when_you_never_close_Riko()
    {
        var wallet = new WalletData();
        DateTime start = new(2026, 12, 27, 18, 0, 0);
        for (int i = 0; i < 6 * 60 + 3 * 24 * 60; i++) wallet.Minute(start.AddMinutes(i));
        Assert.Equal(4 * 200, wallet.Seeds);
    }

    [Fact]
    public void A_file_from_1_8_0_keeps_everything()
    {
        var wallet = System.Text.Json.JsonSerializer.Deserialize<WalletData>("""{"Seeds":5123,"Day":"2026-12-27T00:00:00","EarnedToday":150,"UsedCodes":["abc"],"Owned":["beanie"],"RikoWears":"beanie"}""")!;
        wallet.Repair();
        for (int i = 0; i < 100; i++) wallet.Minute(new DateTime(2026, 12, 27, 20, 0, 0));
        Assert.Equal(5173, wallet.Seeds);
        Assert.Equal("abc", Assert.Single(wallet.UsedCodes));
        Assert.Contains("beanie", wallet.Owned);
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
