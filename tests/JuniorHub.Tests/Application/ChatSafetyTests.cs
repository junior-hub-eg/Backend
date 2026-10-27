using JuniorHub.Application.Chat;

namespace JuniorHub.Tests.Application;

/// <summary>
/// The chat's safety check (27 Oct 2026): the students are 12 to 18, so phone numbers, e-mail addresses and links outside
/// the platform are flagged for the admins.
/// </summary>
public sealed class ChatSafetyTests
{
    private static readonly ChatSafety Safety = new(["junor-hub-front.vercel.app", "juniorhub.demo"]);

    [Theory]
    [InlineData("call me 01012345678")]
    [InlineData("my number is 010 1234 5678")]
    [InlineData("+20 101-234-5678 on whatsapp")]
    [InlineData("رقمي ٠١٠١٢٣٤٥٦٧٨")]
    [InlineData("(02) 2345 6789")]
    [InlineData("0 1 0 1 2 3 4 5 6 7 8")]
    public void Phone_numbers_are_found(string text) =>
        Assert.Contains(ChatSafety.Phone, Safety.Scan(text));

    [Theory]
    [InlineData("https://instagram.com/someone")]
    [InlineData("add me www.tiktok.com/@kid")]
    [InlineData("wa.me/201012345678")]
    [InlineData("join t.me/secretgroup now")]
    [InlineData("discord.gg/abc123")]
    [InlineData("http://fake-junor-hub-front.vercel.app.evil.com/login")]
    public void Links_outside_the_platform_are_found(string text) =>
        Assert.Contains(ChatSafety.Link, Safety.Scan(text));

    [Fact]
    public void Email_addresses_are_found() =>
        Assert.Equal([ChatSafety.Email], Safety.Scan("write to kid2010@gmail.com"));

    [Theory]
    [InlineData("See https://junor-hub-front.vercel.app/learner/messages")]
    [InlineData("the lesson is on www.juniorhub.demo/lessons/3")]
    [InlineData("I scored 95 out of 100 in 2026-10-27, at 10:30")]
    [InlineData("the file is main.py and index.js, e.g. like this")]
    [InlineData("Our squad has 4 members and 12 tasks")]
    [InlineData("pay 1500 or 25000")]
    [InlineData("")]
    public void Ordinary_messages_and_platform_links_pass(string text) =>
        Assert.Empty(Safety.Scan(text));

    [Fact]
    public void Several_findings_come_once_each()
    {
        var found = Safety.Scan("01012345678 or 01198765432, also https://x.com and snapchat.com/add/me");
        Assert.Equal([ChatSafety.Phone, ChatSafety.Link], found);
        Assert.Equal("Phone number, outside link", ChatSafety.Describe(found));
    }
}
