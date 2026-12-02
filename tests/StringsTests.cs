using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using MegaCrit.Sts2.Core.Localization;
using QuickReseed;
using Xunit;

namespace QuickReseed.Tests;

public class StringsTests
{
    // Mirrors LocManager._supportedLanguages in the game.
    private static readonly string[] GameLanguages =
    {
        "eng", "ara", "zhs", "zht", "deu", "esp", "fra", "ind", "ita",
        "jpn", "kor", "pol", "ptb", "rus", "spa", "tha", "tur",
    };

    private static readonly string[] RequiredKeys =
    {
        Strings.ButtonKey, Strings.HeaderKey, Strings.BodyKey,
        Strings.ReplayButtonKey, Strings.ReplayHeaderKey, Strings.ReplayBodyKey,
    };

    private static readonly string[] BodyKeys = { Strings.BodyKey, Strings.ReplayBodyKey };

    private static readonly string[] PlainKeys =
    {
        Strings.ButtonKey, Strings.HeaderKey, Strings.ReplayButtonKey, Strings.ReplayHeaderKey,
    };

    public static IEnumerable<object[]> AllLanguages() => GameLanguages.Select(l => new object[] { l });

    [Fact]
    public void Covers_exactly_the_games_supported_languages()
    {
        Assert.Equal(GameLanguages.OrderBy(l => l), Strings.Languages.OrderBy(l => l));
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Every_language_defines_every_key_and_nothing_else(string language)
    {
        Assert.Equal(RequiredKeys.OrderBy(k => k), Strings.KeysFor(language).OrderBy(k => k));
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Every_entry_is_non_blank(string language)
    {
        foreach (var key in RequiredKeys)
        {
            Assert.False(string.IsNullOrWhiteSpace(Strings.Get(language, key)), $"{language}/{key} is blank");
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Bodies_use_exactly_the_character_and_mode_placeholders(string language)
    {
        foreach (var key in BodyKeys)
        {
            var body = Strings.Get(language, key);
            var placeholders = Regex.Matches(body, @"\{(\d+)\}").Select(m => m.Groups[1].Value).OrderBy(v => v);
            Assert.Equal(new[] { "0", "1" }, placeholders);

            // string.Format throws on stray braces; the popup calls it at click time, so prove it here.
            var formatted = string.Format(body, "CHAR", "MODE");
            Assert.Contains("CHAR", formatted);
            Assert.Contains("MODE", formatted);
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Buttons_and_headers_have_no_format_placeholders(string language)
    {
        foreach (var key in PlainKeys)
        {
            Assert.DoesNotContain("{", Strings.Get(language, key));
        }
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Reseed_and_replay_are_distinguishable(string language)
    {
        // Two adjacent pause-menu buttons; identical labels or popups would make them indistinguishable.
        Assert.NotEqual(Strings.Get(language, Strings.ButtonKey), Strings.Get(language, Strings.ReplayButtonKey));
        Assert.NotEqual(Strings.Get(language, Strings.HeaderKey), Strings.Get(language, Strings.ReplayHeaderKey));
        Assert.NotEqual(Strings.Get(language, Strings.BodyKey), Strings.Get(language, Strings.ReplayBodyKey));
    }

    [Fact]
    public void Simplified_chinese_replay_label_matches_the_requested_name()
    {
        Assert.Equal("同种子重开", Strings.Get("zhs", Strings.ReplayButtonKey));
    }

    [Fact]
    public void Unknown_language_falls_back_to_english()
    {
        Assert.Equal(Strings.Get("eng", Strings.ButtonKey), Strings.Get("xx-not-a-language", Strings.ButtonKey));
    }

    [Fact]
    public void Get_without_language_follows_the_current_game_language()
    {
        LocManager.Instance = new LocManager { Language = "jpn" };
        try
        {
            Assert.Equal(Strings.Get("jpn", Strings.HeaderKey), Strings.Get(Strings.HeaderKey));
        }
        finally
        {
            LocManager.Instance = null;
        }
    }

    [Fact]
    public void Get_without_LocManager_uses_english()
    {
        LocManager.Instance = null;
        Assert.Equal(Strings.Get("eng", Strings.HeaderKey), Strings.Get(Strings.HeaderKey));
    }
}
