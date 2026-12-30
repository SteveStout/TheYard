using System.Globalization;
using System.Text.RegularExpressions;

namespace TheYard.Tests;

/// <summary>
/// The colour and style rules, held by the gate (ADR: The palette, the addendum
/// on the style section). The rules are written on a page a person reads,
/// docs/style/COLOR-STYLE.md, and a rule on a page is followed until the first
/// session that does not read the page. Each rule here fails with a sentence
/// that says what to do, so a change that breaks one learns the rule from the
/// failure.
///
/// <para>Two rules are held elsewhere and are not repeated: every pairing the
/// site makes is measured in src/styles/colors.test.ts, and that nothing which
/// is read is faded is held against the rendered page by tests/e2e/glass.spec.ts.
/// The last fact here holds that those two are still there.</para>
/// </summary>
public class StyleRulesTests
{
    // #region the sheet and the page
    private static string Root => Repo.Root();

    /// <summary>The four token sheets, named for what they control, in the
    /// order styles/globalStyles.ts loads them. Every design value is a token in one of them.</summary>
    private static readonly string[] TokenSheets = ["colors.css", "sizes.css", "typography.css", "effects.css"];

    /// <summary>The four token sheets read as one, as src/lib/styleSheet.ts
    /// reads them for the swatches and the contrast tests.</summary>
    private static string TokenSheet() =>
        string.Join("\n", TokenSheets.Select(name => File.ReadAllText(Path.Combine(Root, "src", "styles", name))));

    /// <summary>True for one of the four token sheets.</summary>
    private static bool IsTokenSheet(string path) =>
        TokenSheets.Any(name => path.EndsWith(Path.DirectorySeparatorChar + name, StringComparison.Ordinal)
            || path.EndsWith("/" + name, StringComparison.Ordinal));

    /// <summary>The shadows, the glass and its fallbacks, the panel look.</summary>
    private static string EffectsSheet() =>
        File.ReadAllText(Path.Combine(Root, "src", "styles", "effects.css"));

    /// <summary>The page's base rules (the body, box sizing, headings), which
    /// set defaults and write no design value of their own.</summary>
    private static string BaseSheet() =>
        File.ReadAllText(Path.Combine(Root, "src", "styles", "base.css"));

    /// <summary>
    /// The Style pages that carry colours, read as one (ADR: The palette, the
    /// addendum on the four pages): Colour and style, and Background and ribbon,
    /// which took the ground's and the ribbons' swatches. Every colour design
    /// token is on one of them, and every figure on either is checked.
    /// </summary>
    private static string StylePage() =>
        string.Join("\n", new[] { "COLOR-STYLE.md", "BACKGROUND-RIBBON.md" }
            .Select(name => File.ReadAllText(Path.Combine(Root, "docs", "style", name))));

    private static readonly Regex Definition =
        new(@"(--[a-z0-9-]+):\s*([^;{}]+);", RegexOptions.Compiled);

    /// <summary>
    /// Every token the sheet gives a six-digit value, by name: written as a hex,
    /// or written as another token and read through to the hex that one comes to
    /// (the styling pass of 25 September: a value is written once). The same
    /// reading as src/lib/contrast.ts's hexTokens, which the swatches and
    /// colors.test.ts use.
    /// </summary>
    private static Dictionary<string, string> Tokens()
    {
        // The first value a name is given is the token, whatever it is: the
        // fallbacks under the sheet give --glass-bg a solid white, and its token is
        // the rgba above them, which is no hex and so is left out rather than read
        // as the fallback's white.
        var written = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in Definition.Matches(WithoutComments(TokenSheet())))
        {
            string value = match.Groups[2].Value.Trim();
            var alias = Regex.Match(value, @"^var\(\s*(--[a-z0-9-]+)\s*\)$");
            written.TryAdd(
                match.Groups[1].Value,
                alias.Success ? alias.Groups[1].Value : Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$") ? value.ToLowerInvariant() : "");
        }

        var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in written.Keys)
        {
            string current = name;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (written.TryGetValue(current, out string? value) && value.Length > 0 && seen.Add(current))
            {
                if (value.StartsWith('#'))
                {
                    tokens[name] = value;
                    break;
                }

                current = value;
            }
        }

        return tokens;
    }

    /// <summary>Source with its comments taken out, so a rule about code is not
    /// broken by a sentence about code.</summary>
    private static string WithoutComments(string source)
    {
        string blocks = Regex.Replace(source, @"/\*.*?\*/", " ", RegexOptions.Singleline);
        return Regex.Replace(blocks, @"(?m)(^|\s)//.*$", " ");
    }

    /// <summary>The stylesheets and components this site writes, the four
    /// token sheets and the tests left out. base.css is in: it sets defaults
    /// and is held to every rule a component is.</summary>
    private static IEnumerable<string> StyledSource() =>
        Repo.FilesWith(".css", ".tsx", ".ts")
            .Where(path => path.Contains(Path.Combine(Root, "src") + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(path => !IsTokenSheet(path))
            .Where(path => !path.EndsWith(".test.ts", StringComparison.Ordinal)
                && !path.EndsWith(".test.tsx", StringComparison.Ordinal));
    // #endregion the sheet and the page

    // #region contrast
    private static double Channel(string hex, int offset)
    {
        double value = int.Parse(hex.AsSpan(offset, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static double Luminance(string hex)
    {
        string h = hex.TrimStart('#');
        return (0.2126 * Channel(h, 0)) + (0.7152 * Channel(h, 2)) + (0.0722 * Channel(h, 4));
    }

    /// <summary>The WCAG contrast ratio, the same arithmetic as src/lib/contrast.ts.</summary>
    private static double Contrast(string a, string b)
    {
        double first = Luminance(a);
        double second = Luminance(b);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    /// <summary>One colour laid over another at a share, as a hex, rounded the
    /// way a screen rounds it.</summary>
    private static string Over(string top, string bottom, double share)
    {
        string t = top.TrimStart('#');
        string b = bottom.TrimStart('#');
        var parts = new[] { 0, 2, 4 }.Select(at =>
        {
            int above = int.Parse(t.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            int below = int.Parse(b.AsSpan(at, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return (int)Math.Round((above * share) + (below * (1 - share)), MidpointRounding.AwayFromZero);
        });
        return "#" + string.Concat(parts.Select(part => part.ToString("x2", CultureInfo.InvariantCulture)));
    }

    private static string Figure(double ratio) => ratio.ToString("0.00", CultureInfo.InvariantCulture);
    // #endregion contrast

    // #region rule one
    /// <summary>
    /// The places a raw colour is right, by file, each with its reason. There
    /// are none today: the last four, a white, a hairline and two scrims, became
    /// tokens when this rule was written. A looser rule would be shorter, and
    /// would stop being a rule.
    /// </summary>
    private static readonly Dictionary<string, string> RawColourAllowed = new(StringComparer.Ordinal);

    [Fact]
    public void No_stylesheet_or_component_carries_a_raw_colour()
    {
        var raw = new Regex(@"#[0-9a-fA-F]{3,8}\b|\brgba?\(|\bhsla?\(", RegexOptions.Compiled);
        var found = new List<string>();
        int read = 0;

        foreach (string path in StyledSource())
        {
            read++;
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            if (RawColourAllowed.ContainsKey(relative))
            {
                continue;
            }

            string[] lines = WithoutComments(File.ReadAllText(path)).Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                foreach (Match match in raw.Matches(lines[i]))
                {
                    found.Add(
                        $"{relative} has the raw colour '{match.Value}': give it a token in src/styles/colors.css, "
                        + "list the token on docs/style/COLOR-STYLE.md, and use var(--the-token) here");
                }
            }
        }

        Assert.True(read > 30, $"only {read} files were read, so this scan is reading the wrong folder");
        Assert.True(found.Count == 0, string.Join(Environment.NewLine, found.Take(20)));
    }
    // #endregion rule one

    // #region rule two
    [Fact]
    public void Every_hex_on_the_style_page_is_a_tokens_value_and_every_colour_token_is_on_the_page()
    {
        var tokens = Tokens();
        string page = StylePage();
        var values = tokens.Values.ToHashSet(StringComparer.Ordinal);
        var wrong = new List<string>();

        foreach (Match match in Regex.Matches(page, @"#[0-9a-fA-F]{6}\b"))
        {
            if (!values.Contains(match.Value.ToLowerInvariant()))
            {
                wrong.Add(
                    $"the Style pages state {match.Value}, which is the value of no token in src/styles/colors.css: "
                    + "the page describes the sheet, so change the page to the sheet's value or name the colour in words");
            }
        }

        foreach (string name in tokens.Keys.Where(name => name.StartsWith("--color-", StringComparison.Ordinal)))
        {
            if (!Regex.IsMatch(page, Regex.Escape(name) + @"(?![a-z0-9-])"))
            {
                wrong.Add(
                    $"{name} is in src/styles/colors.css and on neither docs/style/COLOR-STYLE.md nor docs/style/BACKGROUND-RIBBON.md: "
                    + "add it to the swatches fence of the section it belongs to, with the name a person calls it");
            }
        }

        Assert.True(tokens.Count > 40, $"only {tokens.Count} tokens were read from the sheet");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule two

    // #region rule three
    /// <summary>
    /// Every pairing the page states in words: the two tokens, and the bar the
    /// pairing has to clear (4.5 text, 3.0 marks, 0 where the page states a
    /// distance and not a floor).
    /// </summary>
    private static readonly (string Above, string Below, double Floor)[] Pairings =
    [
        ("--color-on-accent", "--color-accent", 4.5),
        ("--color-accent", "--color-surface", 4.5),
        ("--color-accent", "--color-bg", 4.5),
        ("--color-on-accent", "--color-accent-hover", 4.5),
        ("--color-heading", "--color-accent-soft", 4.5),
        ("--color-accent", "--color-accent-soft", 4.5),
        ("--color-green-dark", "--color-surface", 3.0),
        ("--color-green-dark", "--color-bg", 3.0),
        ("--color-on-accent", "--color-teal-deep", 4.5),
        ("--color-on-accent", "--color-green-dark", 4.5),
        ("--color-on-accent", "--color-teal-header", 4.5),
        ("--color-gold-light", "--color-teal-header", 4.5),
        ("--color-gold-light", "--color-green-dark", 4.5),
        // The resume button's words on the two ends of its gold face (quality1120).
        ("--color-on-gold", "--color-gold-pale", 4.5),
        ("--color-on-gold", "--color-gold", 4.5),
        ("--color-text", "--color-surface", 4.5),
        ("--color-text", "--color-bg", 4.5),
        ("--color-heading", "--color-surface", 4.5),
        ("--color-heading", "--color-bg", 4.5),
        ("--color-text-read", "--color-surface", 4.5),
        ("--color-text-read", "--color-bg", 4.5),
        ("--color-success", "--color-surface", 4.5),
        ("--color-warning", "--color-surface", 4.5),
        ("--color-danger", "--color-surface", 4.5),
        ("--color-series-1", "--color-surface", 3.0),
        ("--color-series-2", "--color-surface", 3.0),
        ("--color-series-3", "--color-surface", 3.0),
        ("--color-who-people", "--color-surface", 3.0),
        ("--color-who-scanners", "--color-surface", 3.0),
        ("--color-who-self", "--color-surface", 3.0),
        // The Mark VII marks (the tweaks pass, 25 September): graphics, so 3.0. The first two
        // series are these two since the styling pass, told apart by hue and not by light.
        ("--color-mark-teal", "--color-surface", 3.0),
        ("--color-mark-gold", "--color-surface", 3.0),
        ("--color-mark-teal", "--color-bg", 3.0),
        ("--color-mark-gold", "--color-bg", 3.0),
        // The bar's dark tone as a small label's ink, the one gold that is text (ADR-016, the addendum on gold as label ink).
        ("--color-gold-bar-dark", "--color-surface", 4.5),
        ("--color-gold-bar-dark", "--color-bg", 4.5),
        // Distances the page states, which are reasons and not floors.
        ("--color-accent", "--color-success", 0),
        ("--color-teal-deep", "--color-success", 0),
        ("--color-gold", "--color-surface", 0),
        ("--color-gold-light", "--color-surface", 0),
    ];

    [Fact]
    public void Every_contrast_figure_on_the_style_page_is_the_figure_the_tokens_give_and_clears_its_bar()
    {
        var tokens = Tokens();
        string page = StylePage();
        var wrong = new List<string>();
        var computed = new HashSet<string>(StringComparer.Ordinal);

        foreach ((string above, string below, double floor) in Pairings)
        {
            double ratio = Contrast(tokens[above], tokens[below]);
            computed.Add(Figure(ratio));
            if (ratio < floor)
            {
                wrong.Add(
                    $"{above} on {below} reads {Figure(ratio)} and the pairing needs {floor.ToString("0.0", CultureInfo.InvariantCulture)}: "
                    + "deepen the token until it clears, and record the new figure in ADR-016 and on the style page");
            }
        }

        // The worst case behind a word: the watermark's darkest ink, the accent, at the watermark's
        // strength on the page ground, seen through a glass panel, with the faintest text colour on it.
        string sheet = TokenSheet();
        double strength = double.Parse(
            Regex.Match(sheet, @"--watermark-opacity:\s*([0-9.]+)\s*;").Groups[1].Value, CultureInfo.InvariantCulture);
        double glass = double.Parse(
            Regex.Match(sheet, @"--glass-bg:\s*rgba\(255, 255, 255, ([0-9.]+)\)").Groups[1].Value, CultureInfo.InvariantCulture);
        string stroke = Over(tokens["--color-accent"], tokens["--color-bg"], strength);
        string throughPanel = Over("#ffffff", stroke, glass);
        double weakest = Contrast(tokens["--color-text-faint"], throughPanel);
        computed.Add(Figure(weakest));
        if (weakest < 4.5)
        {
            wrong.Add(
                $"the faint text colour reads {Figure(weakest)} through a panel over the watermark at its worst and needs 4.5: "
                + "lower --watermark-opacity or raise the white in --glass-bg");
        }

        // And the other way: a figure on the page that no pairing here gives is a figure nobody checks.
        foreach (Match match in Regex.Matches(page, @"(?<![\d.])\d{1,2}\.\d{2}(?!\d)"))
        {
            if (!computed.Contains(match.Value))
            {
                wrong.Add(
                    $"the Style pages state {match.Value}, which no pairing in StyleRulesTests gives: "
                    + "either the figure is stale, so recompute it from the tokens, or the pairing is new, so add it to Pairings");
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong.Distinct()));
    }
    // #endregion rule three

    // #region rule four
    [Fact]
    public void No_chart_series_is_a_status_colour_and_a_line_takes_a_status_tone_only_for_server_errors()
    {
        var tokens = Tokens();
        var wrong = new List<string>();
        var status = tokens
            .Where(entry => Regex.IsMatch(entry.Key, @"^--color-(success|warning|danger|live)$"))
            .ToList();
        Assert.True(status.Count == 4, "the sheet should carry the four status colours");

        foreach (var series in tokens.Where(entry => entry.Key.StartsWith("--color-series-", StringComparison.Ordinal)))
        {
            foreach (var state in status.Where(state => state.Value == series.Value))
            {
                wrong.Add(
                    $"{series.Key} has the value of {state.Key}: a series is an identity and a status colour is a state, "
                    + "and a series drawn in one reads as an alarm. Give the series a colour that means nothing else");
            }
        }

        // The charts' lines are toned in the Admin tab and its cards, a folder each since the
        // folders by component (the workbench, every card, the charts), all under components/admin.
        // 'bad' is the one status tone a line may take, and only the server errors series may take it.
        string panel = WithoutComments(string.Join(
            "\n",
            Directory.EnumerateFiles(Path.Combine(Root, "src", "components", "admin"), "*.tsx", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText)));
        foreach (Match tones in Regex.Matches(panel, @"tones=\{\[([^\]]*)\]\}"))
        {
            string[] each = tones.Groups[1].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            foreach (string tone in each.Where(tone => tone is "'good'" or "'warn'"))
            {
                wrong.Add($"a chart passes the tone {tone}: there is no good line and no warning line, only series and server errors");
            }
        }

        int bad = Regex.Matches(panel, @"'bad'\s*,|\[\s*'bad'").Count;
        int serverErrors = Regex.Matches(panel, @"series\('5xx'").Count;
        Assert.True(serverErrors >= 1, "the traffic card's server errors series should be where this test looks for it");
        if (Regex.Matches(panel, @"tones=\{\[[^\]]*'bad'[^\]]*\]\}").Count > serverErrors)
        {
            wrong.Add(
                $"{bad} lines take the danger tone and only {serverErrors} of them is server errors: "
                + "the danger colour on a line is for a server error and nothing else");
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule four

    // #region rule five
    /// <summary>Where gold is trim, by file, with what it trims there.</summary>
    private static readonly Dictionary<string, string> GoldAllowed = new(StringComparer.Ordinal)
    {
        ["src/app/App.module.css"] = "the rule under the phone's header, the site name on it, its focus rings",
        ["src/app/InventoryView.module.css"] = "the ring round Load more",
        ["src/components/shared/Verified/Verified.module.css"] = "the thin edge round the Verified seal and its check, and the rule over its way on",
        ["src/components/shared/WhatThisIs/WhatThisIs.module.css"] = "the small square before each of the six doors under what the site is, as the identity1210 redraw draws them",
        ["src/components/shared/Strengths/Strengths.module.css"] = "the 3 px rule over each strength and its number in the bar's dark tone, about 6 to 1 on white, as the strengths1201 picture draws them",
        ["src/components/layout/SideNav/SideNav.module.css"] = "the rule under the rail's brand block, the site name on it, its focus rings, the Blog row's NEW POST trim",
        ["src/components/landing/PulseBand/PulseBand.module.css"] = "the home page's band on the dark live panel, as the saleshome1120 picture draws it: the light gold marks set through the chart tokens, the gauges' fill and the bars, and the light gold links with their gold underline, never on a light ground",
        ["src/components/landing/NewestPost/NewestPost.module.css"] = "the home page's NEW POST badge, the same trim as the Blog row's in the rail",
        ["src/components/account/AccountPanel/AccountPanel.module.css"] = "the Account title's underline, the same trim as the Admin title's",
        ["src/components/blog/BlogPage/BlogPage.module.css"] = "the Blog title's underline, the same trim as the Admin title's",
        ["src/components/review/ReviewPage/ReviewPage.module.css"] = "the review route's title underline, the same trim as the Blog title's",
        ["src/components/review/ReviewPath/PathTile.module.css"] = "the short path's tiles, as the whole-page picture draws them: the soft area and the dashed mark at the ratchet on the quality spark, its caption in the bar's dark tone, the lot's wheels and the three dots of the room bidding",
        ["src/components/review/ReviewVerdict/ReviewVerdict.module.css"] = "the first screen's claim underline, the ring round its one primary button and the slashes in its eyebrow, as the approved mockup draws them",
        ["src/components/recommendations/RecommendationsPage/RecommendationsPage.module.css"] = "the recommendations page's title underline and the rule beside each recommendation's words, as the approved mockup draws them",
        ["src/components/landing/LandingBanners/LandingBanners.module.css"] = "the ring round each banner's icon, the landing tiles' own trim",
        ["src/components/blog/BlogPostCard/BlogPostCard.module.css"] = "the ring round the author's photo in each byline, as the look1127 blog design draws it",
        ["src/components/shared/AuthorCard/AuthorCard.module.css"] = "the ring round his photo on the blog's author card, as the look1127 blog design draws it",
        ["src/components/landing/HelloLine/HelloLine.module.css"] = "the ring round his photo in the home page's hello row, the author card's own trim",
        ["src/components/about/AboutLead/AboutLead.module.css"] = "the label over each of How I lead's three stories in the bar's dark tone, 6.35 on white, the personal rows' own label",
        ["src/components/about/AboutRow/AboutRow.module.css"] = "a personal row's gold top rule and brackets and its Away from the keyboard label in the bar's dark tone, about 6 to 1 on white, as the look1127 About design draws them",
        ["src/components/about/AboutPage/AboutPage.module.css"] = "the ring round the head's one primary button, the review route's own, as the look1127 About design draws it",
        ["src/components/blog/BlogSlideCard/BlogSlideCard.module.css"] = "the short rule over an Every post card's title on its teal band, option A of the blogheads1228 mock",
        ["src/components/blog/PostTitleLink/PostTitleLink.module.css"] = "the underline under a post's title on hover, the same trim as a door's, as the findable1120 picture's sheet draws it",
        ["src/components/admin/shared/card.module.css"] = "the ring round the chosen window button",
        ["src/library/DocProse.module.css"] = "a document title's underline, the tick on a heading's rule",
        ["src/library/StyleBlocks.module.css"] = "the gold ring round each Style tile's badge, the landing tile's trim",
        ["src/library/AuthorPage.module.css"] = "the Author page: the tick on a panel's rule, the title's underline, the ring round the first button, the top edge of every other headed block",
        ["src/components/landing/Landing/Landing.module.css"] = "the landing title's underline, the ring round each tile's icon",
        ["src/components/landing/TechStack/TechStack.module.css"] = "the Tech stack panel: the rule under the table's head, the Delivery layer's edge, the chips' outline and the eyebrow on the dark band, as the approved preview draws them",
        ["src/components/landing/TechStack/TechStackAws.module.css"] = "the On AWS column: the gold note on the dark band (6.71 on the dark green) and the AWS pill on the gold button's face with its dark ink, as the awsmap1130 picture draws them",
        ["src/components/admin/CloudChart/CloudChart.module.css"] = "a deploy's line on a Cloud card's chart, in the bar's dark tone, about 6 to 1 on white, as the approved mockups draw it",
        ["src/components/admin/CloudDial/CloudDial.module.css"] = "the dot at a dial's 30-day 95th, in the bar's dark tone, as the approved mockups draw it",
        ["src/lib/cloudChartKey.ts"] = "the sample of a roll's mark in a Cloud card's chart key, the same dark gold as the roll's line in CloudChart.module.css, never words",
        ["src/lib/seriesKey.ts"] = "the second of the four colours a chart panel's lines share, and its chip in the key, in the bar's dark tone, about 6 to 1 on white, the same dark gold CloudChart.module.css already draws a second series in, as the boxtweaks1223 mock draws it; never words",
        ["src/styles/pills.css"] = "the resume button's gold face and its dark gold edge, the one gold fill, as the quality1120 picture draws it",
        ["src/styles/sales.css"] = "the sales pages' trim, as the sales1120 picture draws it: the gold bar along the dark live panel's top, the gold rule between a case card's body and its panel, the gold underline under a door, the gold labels on the dark panel",
        ["src/components/shared/PdfMark/PdfMark.module.css"] = "the edge of the small PDF page on the resume button, in the bar's dark tone",
        ["src/components/shared/QualityChart/QualityChart.module.css"] = "the Quality page's charts: the slip's band and its words, the ratchet's gold mark, THE RATCHET and a floor's dashed line, never a series, as the quality1120 picture draws them",
        ["src/library/QualityBlocks.module.css"] = "the Quality page's readouts: the gold rule along each readout's top, as the quality1120 picture draws it",
        ["src/library/QualityLayers.module.css"] = "the Quality page's two layers as the quality1123 picture draws them: the gold rule along each lede readout and promise tile, the readout's label in light gold on the header's dark ground, and the gold ring of each fold's mark, never data on white",
        ["src/library/DocBar.module.css"] = "a document window's title bar: the gold bar under the header gradient, the flat gold where a browser has no border-image",
        ["src/components/admin/ForemanCard/ForemanCard.module.css"] = "the left rule of the Foreman's Graded box, as the foundry1130 picture draws it, never its words",
        ["src/components/factory/FactoryArt/FactoryArt.module.css"] = "the gold strokes of a factory card's picture on its dark teal ground, never on white, as the factory page's mock draws them",
        ["src/components/factory/FactoryMedia/FactoryMedia.module.css"] = "the belt along the foot of a factory picture while a lane builds, on the dark teal ground, as the factory page's mock draws it",
        ["src/components/factory/FactoryBand/FactoryBand.module.css"] = "the band's mark for the stage a lane is in now: its gold top rule and its words in the bar's dark tone, about 6 to 1 on white, as the factory page's mock draws them",
        ["src/components/factory/FactoryStages/FactoryStages.module.css"] = "the ring round the stage a lane is in now, on the pale gold, with its number in the bar's dark tone, as the factory page's mock draws it",
        ["src/components/factory/FactoryLane/FactoryLane.module.css"] = "the before bar of a lane's What changed, a mark beside its figure and never its words, as the factory page's mock draws it",
        ["src/components/factory/GateLine/GateLine.module.css"] = "the AI writes station's badge on the gate line, light gold with its gold ring and its letters in the deep teal, never words on white, as the gate line's mock draws it",
        ["src/components/factory/GateCharts/GateCharts.module.css"] = "the rate limited part of CodeRabbit's weekly bars and its chip in the key, a series and never words, as the Gates tab's mock draws it",
        ["src/components/landing/FactoryStrip/FactoryStrip.module.css"] = "the home strip's Watch link in the light gold on the dark live panel, never on a light ground, as the factory page's mock draws it",
        ["src/components/shared/WorkingLock/WorkingLock.module.css"] = "the sweep round the working lock's ring and its glow, never its words, as look D of the approved mock draws it",
    };

    [Fact]
    public void Gold_is_used_only_by_the_header_the_brand_mark_and_the_named_trim()
    {
        var wrong = new List<string>();
        foreach (string path in StyledSource())
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string source = WithoutComments(File.ReadAllText(path));
            if (!Regex.IsMatch(source, @"--(color-gold(-light)?|rule-gold|ring-gold)\b") || GoldAllowed.ContainsKey(relative))
            {
                continue;
            }

            wrong.Add(
                $"{relative} uses a gold token. Gold is trim: about 2 to 1 on white, so it is never text and never data, "
                + "and beside the amber warning it reads as a warning. If this is trim, add the file to GoldAllowed with what it trims");
        }

        // And where it is allowed, it is never the colour of words on a light ground or the stroke of a chart's line.
        // Every sheet of the Admin tab, a folder each since the stylesheet split (ADR: The Admin tab, as a product).
        string panel = WithoutComments(string.Join(
            "\n",
            Directory.EnumerateFiles(Path.Combine(Root, "src", "components", "admin"), "*.module.css", SearchOption.AllDirectories)
                .Order(StringComparer.Ordinal)
                .Select(File.ReadAllText)));
        foreach (Match rule in Regex.Matches(panel, @"\.(\w*Line|tile\w*|ring\w*)\s*\{[^}]*--(color-gold|rule-gold|ring-gold)[^}]*\}"))
        {
            wrong.Add($"the rule .{rule.Groups[1].Value} uses gold: gold is never a chart's line, a tile's top or a ring");
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule five

    // #region the gold bar
    /// <summary>
    /// The gold bar (ADR-016, the addendum of 29 September): a page title's
    /// underline is drawn as the bar, dark at both ends and bright in the
    /// middle, so every rule that draws the flat gold under a title also takes
    /// the bar as its border image. The flat gold stays as what a browser
    /// without border-image draws.
    /// </summary>
    [Fact]
    public void Every_page_title_underline_is_the_gold_bar()
    {
        string sheet = WithoutComments(TokenSheet());
        Assert.True(
            Regex.IsMatch(sheet, @"--gradient-gold:\s*linear-gradient\(\s*90deg,\s*var\(--color-gold-bar-dark\) 0%"),
            "--gradient-gold should be the gold bar, left to right, from the bar's dark end, in src/styles/colors.css");

        var wrong = new List<string>();
        int found = 0;
        foreach (string path in StyledSource().Where(path => path.EndsWith(".css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string source = WithoutComments(File.ReadAllText(path));
            foreach (Match rule in Regex.Matches(source, @"\{[^{}]*border-bottom:\s*var\(--rule-gold\);[^{}]*\}"))
            {
                found++;
                if (!rule.Value.Contains("border-image: var(--gradient-gold) 1;", StringComparison.Ordinal))
                {
                    wrong.Add($"{relative} draws a title's gold underline without the bar: add border-image: var(--gradient-gold) 1; beside it");
                }
            }
        }

        // Four since the inventory's and Admin's titles became the shared page head's (sales.css, op-title), one rule
        // where there were three (ADR: One layout on every page).
        Assert.True(found >= 4, $"only {found} title underlines were found, so this scan is reading the wrong files");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion the gold bar

    // #region rule six
    [Fact]
    public void The_header_gradient_is_defined_once_and_every_header_bar_uses_it()
    {
        string sheet = WithoutComments(TokenSheet());
        Assert.True(
            Regex.Matches(sheet, @"--gradient-header\s*:").Count == 1,
            "--gradient-header should be defined exactly once, in src/styles/colors.css");

        var wrong = new List<string>();
        foreach (string path in StyledSource().Where(path => path.EndsWith(".css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string source = WithoutComments(File.ReadAllText(path));
            if (Regex.IsMatch(source, @"--gradient-header\s*:"))
            {
                wrong.Add($"{relative} defines --gradient-header: there is one gradient and it lives in the token sheet");
            }

            foreach (Match rule in Regex.Matches(source, @"\{[^}]*background:\s*var\(--color-header\)[^}]*\}"))
            {
                if (!rule.Value.Contains("var(--gradient-header)", StringComparison.Ordinal))
                {
                    wrong.Add(
                        $"{relative} paints a header bar with the flat header colour and no gradient: "
                        + "add background-image: var(--gradient-header) beside it");
                }
            }
        }

        string[] bars = ["src/app/App.module.css", "src/components/layout/SideNav/SideNav.module.css"];
        foreach (string bar in bars)
        {
            string source = File.ReadAllText(Path.Combine(Root, bar.Replace('/', Path.DirectorySeparatorChar)));
            if (!source.Contains("var(--gradient-header)", StringComparison.Ordinal))
            {
                wrong.Add($"{bar} holds a header bar and does not use var(--gradient-header)");
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule six

    // #region rule seven
    [Fact]
    public void The_rules_held_elsewhere_are_still_held_there()
    {
        string glass = File.ReadAllText(Path.Combine(Root, "tests", "e2e", "glass.spec.ts"));
        Assert.True(
            Regex.Matches(glass, @"fadedContent\(page\)\)\.toEqual\(\[\]\)").Count >= 2,
            "tests/e2e/glass.spec.ts should hold that nothing which is read is faded, on the inventory and on the Admin tab");
        Assert.True(
            Regex.Matches(glass, @"quietWordsOnTheBareGround\(page\)\)\.toEqual\(\[\]\)").Count >= 3,
            "tests/e2e/glass.spec.ts should hold that a quiet word is never on the bare ground, on the inventory, a vehicle's page and the Admin tab");

        string measured = File.ReadAllText(Path.Combine(Root, "src", "styles", "colors.test.ts"));
        Assert.True(
            measured.Contains("region teal-and-gold", StringComparison.Ordinal)
                && measured.Contains("region glass", StringComparison.Ordinal),
            "src/styles/colors.test.ts should still measure the teal and gold pairings and the watermark at its worst");
    }
    // #endregion rule seven

    // #region rule eight
    /// <summary>
    /// One consistent experience, from tokens (1.0.3.9). The sweep of every
    /// view at three widths in two engines found three focus rings, eight
    /// button heights for the same kinds of control, two input borders and
    /// radii, and one heading at the wrong weight. Each is a token now, and
    /// this holds every sheet to them: an outline is one of the three ring
    /// tokens and is followed by an offset token; every control named below
    /// takes its height from a height token; every page title takes its weight
    /// from the title token.
    /// </summary>
    [Fact]
    public void Every_focus_ring_control_height_and_title_weight_comes_from_the_token_sheet()
    {
        var wrong = new List<string>();
        var ring = new Regex(@"outline:\s*([^;]+);", RegexOptions.Compiled);
        var offset = new Regex(@"outline-offset:\s*([^;]+);", RegexOptions.Compiled);
        int rings = 0;

        foreach (string path in StyledSource().Where(path => path.EndsWith(".css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string css = WithoutComments(File.ReadAllText(path));
            foreach (Match match in ring.Matches(css))
            {
                string value = match.Groups[1].Value.Trim();
                if (value == "none" || value == "0")
                {
                    continue;
                }
                rings++;
                if (value is not ("var(--focus-ring)" or "var(--focus-ring-on-dark)" or "var(--focus-ring-warning)"))
                {
                    wrong.Add($"{relative} draws a focus ring as '{value}': use var(--focus-ring), var(--focus-ring-on-dark) or var(--focus-ring-warning)");
                    continue;
                }
                string after = css[(match.Index + match.Length)..];
                var next = offset.Match(after);
                if (!next.Success || next.Index > 80)
                {
                    wrong.Add($"{relative} draws a focus ring with no outline-offset token after it");
                }
                else if (next.Groups[1].Value.Trim() is not ("var(--focus-ring-offset)" or "var(--focus-ring-inset)"))
                {
                    wrong.Add($"{relative} sets an outline-offset of '{next.Groups[1].Value.Trim()}': use var(--focus-ring-offset) or var(--focus-ring-inset)");
                }
            }
        }
        Assert.True(rings > 25, $"only {rings} focus rings were read, so this scan is reading the wrong files");

        // The controls, by sheet and selector, and the height token each takes.
        var controls = new (string Sheet, string Selector, string Token)[]
        {
            ("src/components/admin/shared/card.module.css", ".back", "--pill-height"),
            ("src/components/account/AccountPanel/AccountPanel.module.css", ".back", "--pill-height"),
            ("src/components/vehicle/VehicleDetail/VehicleDetail.module.css", ".back", "--pill-height"),
            ("src/library/DocBar.module.css", ".copyLink", "--pill-height"),
            ("src/library/DocBar.module.css", ".close", "--pill-height"),
            ("src/components/account/AccountPanel/AccountPanel.module.css", ".input", "--control-height"),
            ("src/components/account/AccountPanel/AccountPanel.module.css", ".primary,\n.secondary", "--control-height"),
            ("src/components/vehicle/BidPanel/BidPanel.module.css", ".bidButton", "--control-height"),
            ("src/components/inventory/FilterBar/FilterBar.module.css", ".searchInput", "--control-height"),
            ("src/components/inventory/FilterBar/FilterBar.module.css", ".select", "--control-height"),
            ("src/library/AuthorPage.module.css", ".prose :global(.author-button)", "--control-height-lg"),
        };
        foreach (var (sheet, selector, token) in controls)
        {
            string block = RuleBlock(sheet, selector);
            if (!block.Contains($"min-height: var({token});", StringComparison.Ordinal))
            {
                wrong.Add($"{sheet} {selector.Replace("\n", " ")} should take its height from var({token})");
            }
        }
        var titles = new (string Sheet, string Selector)[]
        {
            // The page head's title, which the landing pages, the stack, the inventory and Admin all draw
            // (ADR: One layout on every page).
            ("src/styles/sales.css", ".op-title"),
            ("src/components/account/AccountPanel/AccountPanel.module.css", ".title"),
            ("src/components/vehicle/VehicleDetail/VehicleDetail.module.css", ".title"),
        };
        foreach (var (sheet, selector) in titles)
        {
            if (!RuleBlock(sheet, selector).Contains("font-weight: var(--title-weight);", StringComparison.Ordinal))
            {
                wrong.Add($"{sheet} {selector} should take its weight from var(--title-weight)");
            }
        }
        // A pixel height on a control belongs in the sheet, not in a component's module.
        foreach (string path in StyledSource().Where(path => path.EndsWith(".module.css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            foreach (Match match in Regex.Matches(WithoutComments(File.ReadAllText(path)), @"min-height:\s*(34|40|44|48)px;"))
            {
                wrong.Add($"{relative} writes 'min-height: {match.Groups[1].Value}px' where a height token belongs");
            }
        }

        // And the operator's look (the workbench, 2026-09-24): the rule, the brackets, the readout and the ring.
        foreach (string token in new[] { "--pill-height", "--control-height", "--control-height-lg", "--focus-ring", "--focus-ring-on-dark", "--focus-ring-offset", "--focus-ring-inset", "--title-weight", "--badge-weight", "--input-border", "--input-radius", "--icon-sm", "--icon-md", "--icon-stroke", "--rule-panel", "--rule-tile", "--bracket-size", "--bracket-stroke", "--readout-size", "--readout-tracking", "--ring-track", "--ring-fill-teal", "--ring-fill-gold" })
        {
            if (!TokenSheet().Contains(token + ":", StringComparison.Ordinal))
            {
                wrong.Add($"the token sheets (src/styles/sizes.css for a size, effects.css for the panel look) should define {token}");
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    /// <summary>The declarations of one rule, from its selector to the closing brace, without comments.</summary>
    private static string RuleBlock(string sheet, string selector)
    {
        string css = WithoutComments(File.ReadAllText(Path.Combine(Root, sheet.Replace('/', Path.DirectorySeparatorChar))));
        int at = css.IndexOf(selector + " {", StringComparison.Ordinal);
        Assert.True(at >= 0, $"{sheet} has no rule '{selector.Replace("\n", " ")}'");
        int end = css.IndexOf('}', at);
        return css[at..end];
    }
    // #endregion rule eight

    // #region rule nine, the one face
    /// <summary>
    /// One face for the whole site (Steve, 2026-09-24: IBM Plex Sans, "the best
    /// for phones and tablets"). The token names it first; no sheet or component
    /// names Poppins, the face before it, outside a comment; and a monospaced
    /// face is only ever the code token, on code: a reading is the one face
    /// with tabular figures, which the body sets once.
    /// </summary>
    [Fact]
    public void The_one_face_is_IBM_Plex_Sans_and_monospace_is_only_code()
    {
        var wrong = new List<string>();
        string sheet = WithoutComments(TokenSheet());
        if (!Regex.IsMatch(sheet, @"--font-sans:\s*'IBM Plex Sans',"))
        {
            wrong.Add("src/styles/typography.css should name 'IBM Plex Sans' first in --font-sans");
        }
        if (!Regex.IsMatch(WithoutComments(BaseSheet()), @"body\s*\{[^}]*font-variant-numeric:\s*tabular-nums;"))
        {
            wrong.Add("src/styles/base.css should set tabular figures on body, once, for every reading");
        }

        foreach (string path in StyledSource().Concat(TokenSheets.Select(name => Path.Combine(Root, "src", "styles", name))))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string source = WithoutComments(File.ReadAllText(path));
            if (source.Contains("Poppins", StringComparison.Ordinal))
            {
                wrong.Add($"{relative} names Poppins: the face is IBM Plex Sans, through var(--font-sans)");
            }
            if (!IsTokenSheet(relative)
                && Regex.IsMatch(source, @"font-family:[^;]*monospace"))
            {
                wrong.Add($"{relative} writes a monospaced face of its own: code takes var(--font-code), and a reading takes the one face");
            }
        }

        // The code token is for code: a selector that takes it names code, a pre or a stack.
        foreach (string path in StyledSource().Where(path => path.EndsWith(".css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            foreach (Match rule in Regex.Matches(WithoutComments(File.ReadAllText(path)), @"([^{}]+)\{[^}]*var\(--font-code\)[^}]*\}"))
            {
                string selector = rule.Groups[1].Value.Trim();
                if (!Regex.IsMatch(selector, @"code|pre|\.sql|\.detail"))
                {
                    wrong.Add($"{relative} gives the code face to '{selector}', which is not code");
                }
            }
        }

        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule nine, the one face

    // #region rule ten, the width scale
    /// <summary>
    /// One width scale (the styling pass of 25 September). The sheets had
    /// grown eleven breakpoints, 479, 30rem, 560, 599, 600, 601, 639, 720,
    /// 767, 900 and 1023, several a pixel apart and meaning the same step, and
    /// a width under zoom (639.5) could fall between a max-width and the
    /// min-width a pixel over it. Six steps now, in src/lib/breakpoints.ts:
    /// a stylesheet writes (min-width: N) above a step and (max-width: N - 0.02)
    /// under it, an image's sizes attribute the same, and a component asks for
    /// a width only through the constants, never with a query of its own. A
    /// container query measures its own box, not the screen, and keeps its own widths.
    /// </summary>
    [Fact]
    public void Every_width_a_page_asks_about_is_a_step_on_the_one_scale()
    {
        int[] steps = [480, 640, 768, 1024, 1280, 1440];
        var allowed = steps.Select(step => $"(min-width: {step}px)")
            .Concat(steps.Select(step => $"(max-width: {(step - 0.02).ToString("0.00", CultureInfo.InvariantCulture)}px)"))
            .ToHashSet(StringComparer.Ordinal);
        string scale = File.ReadAllText(Path.Combine(Root, "src", "lib", "breakpoints.ts"));
        var wrong = new List<string>();
        int read = 0;

        var data = Repo.FilesWith(".json")
            .Where(path => path.Contains(Path.Combine(Root, "src") + Path.DirectorySeparatorChar, StringComparison.Ordinal));
        foreach (string path in StyledSource().Concat(data))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            string source = path.EndsWith(".json", StringComparison.Ordinal) ? File.ReadAllText(path) : WithoutComments(File.ReadAllText(path));
            // Range syntax, (width < 640px), would pass the scan below unread.
            foreach (Match range in Regex.Matches(source, @"\((?:width|height)\s*[<>=]"))
            {
                wrong.Add($"{relative} writes a range query {range.Value}: write (min-width: N) or (max-width: N minus 0.02) from the scale, so this rule can read it");
            }
            if (path.EndsWith(".tsx", StringComparison.Ordinal) && Regex.IsMatch(source, @"matchMedia\(\s*['""`][^'""`]*width"))
            {
                wrong.Add($"{relative} asks window.matchMedia a width of its own: import the step from src/lib/breakpoints.ts (a preference such as reduced motion is not a width, and passes)");
            }
            // A stylesheet's media queries (a container query measures its box, not the
            // screen, and keeps its own widths); in script, every query it writes.
            string asked = path.EndsWith(".css", StringComparison.Ordinal)
                ? string.Join(" ", Regex.Matches(source, @"@media[^{]+").Select(media => media.Value))
                : source;
            foreach (Match query in Regex.Matches(asked, @"\((?:min|max)-width:\s*[^)]*\)"))
            {
                read++;
                if (!allowed.Contains(query.Value))
                {
                    wrong.Add($"{relative} asks about {query.Value}: use a step of the scale in src/lib/breakpoints.ts, (min-width: N) above it and (max-width: N minus 0.02) under it");
                }
            }
            if (path.EndsWith(".tsx", StringComparison.Ordinal) && Regex.IsMatch(source, @"use(MediaQuery|Matches)\(\s*['""`]"))
            {
                wrong.Add($"{relative} asks a media query of its own: import the step from src/lib/breakpoints.ts");
            }
        }
        foreach (Match constant in Regex.Matches(scale, @"export const [A-Z0-9_]+ = '([^']+)';"))
        {
            if (!allowed.Contains(constant.Groups[1].Value))
            {
                wrong.Add($"src/lib/breakpoints.ts exports {constant.Groups[1].Value}, which is not a step of the scale");
            }
        }

        Assert.True(read > 20, $"only {read} width queries were read, so this scan is reading the wrong files");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule ten, the width scale

    // #region rule eleven, values from the sheet
    /// <summary>
    /// Every size, weight, corner, tracking, layer and strength a stylesheet
    /// writes comes from the token sheet (the styling pass of 25 September): a
    /// font size is a token or a share of the size around it (0.9em), a weight,
    /// a radius, a stacking layer and an opacity are tokens, and a letter spacing
    /// is one of the two trackings. A calc() may nudge a token by a hairline of a
    /// pixel or two and multiply it, nothing more. The fonts sheet declares the
    /// face's weight range and is left out. A zero, a full one for an opacity,
    /// 50 per cent (a circle) and inherit are not values of a design and pass.
    /// A drawing's own geometry in a component (a chart's rx, its viewBox) is
    /// the drawing's units and is not read here.
    /// </summary>
    [Fact]
    public void Every_size_weight_corner_tracking_and_layer_comes_from_the_token_sheet()
    {
        var properties = new Regex(
            @"(?<![-\w])(font|font-size|font-weight|border(?:-[a-z]+)*-radius|z-index|letter-spacing|opacity|fill-opacity|stroke-opacity):\s*([^;{}]+)(?:;|(?=\}))",
            RegexOptions.Compiled);
        var number = new Regex(@"-?\d*\.?\d+([a-z%]*)", RegexOptions.Compiled);
        var wrong = new List<string>();
        int read = 0;

        foreach (string path in StyledSource().Where(path => path.EndsWith(".css", StringComparison.Ordinal) && !path.EndsWith("fonts.css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            foreach (Match match in properties.Matches(WithoutComments(File.ReadAllText(path))))
            {
                read++;
                string property = match.Groups[1].Value;
                string value = match.Groups[2].Value.Trim();
                // Every token taken out, then each calc() read for what is left in it: a
                // multiplier, or a hairline of a pixel or two that nudges a token (the
                // radius inside a border, calc(var(--radius-glass) - 1px)), and nothing else.
                string left = Regex.Replace(value, @"var\(--[a-z0-9-]+\)", " ");
                bool fine = true;
                foreach (Match calc in Regex.Matches(left, @"calc\((?:[^()]|\([^()]*\))*\)"))
                {
                    foreach (Match figure in number.Matches(calc.Value))
                    {
                        string unit = figure.Groups[1].Value;
                        double amount = Math.Abs(double.Parse(figure.Value[..^unit.Length], CultureInfo.InvariantCulture));
                        fine &= unit.Length == 0 || (unit == "px" && amount <= 2);
                    }
                }
                left = Regex.Replace(left, @"calc\((?:[^()]|\([^()]*\))*\)", " ");
                bool opacity = property.EndsWith("opacity", StringComparison.Ordinal);
                fine &= left.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(part =>
                    part is "0" or "inherit"
                    || (!opacity && part is "normal" or "50%")
                    || (opacity && part == "1")
                    || (property == "font-size" && Regex.IsMatch(part, @"^\d*\.?\d+em$")));
                if (!fine)
                {
                    wrong.Add($"{relative} writes '{property}: {value}': take the value from the token sheet for its kind (sizes.css for a size, radius or layer, typography.css for a font size or weight, effects.css for an opacity), adding a token there if the role is new");
                }
            }
        }

        Assert.True(read > 150, $"only {read} declarations were read, so this scan is reading the wrong files");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule eleven, values from the sheet

    // #region rule twelve, a value written once
    /// <summary>
    /// A colour is written once (the styling pass of 25 September). The sheet
    /// carried white four times, the deep teal twice, the accent three times
    /// and the old body ink in the sidebar after the body had moved on, so a
    /// palette change had to find every copy and one had been missed. A token
    /// that repeats another's colour is written as that token, var(--other),
    /// and a see-through tint of one is mixed from it, never copied as an rgba
    /// of its channels. The glass's white shares are the one rgba the sheet
    /// writes, because the tests read the share off them.
    /// </summary>
    [Fact]
    public void Every_colour_is_written_once_and_a_tint_is_mixed_from_its_token()
    {
        // The fallbacks are the last thing in effects.css; everything before them,
        // in all four sheets, is where a token is defined.
        string effects = WithoutComments(EffectsSheet());
        int fallbacks = effects.IndexOf("@supports", StringComparison.Ordinal);
        Assert.True(fallbacks > 0, "src/styles/effects.css should keep its glass fallbacks under @supports, after the tokens");
        string others = string.Join("\n", TokenSheets.Where(name => name != "effects.css")
            .Select(name => WithoutComments(File.ReadAllText(Path.Combine(Root, "src", "styles", name)))));
        string roots = others + "\n" + effects[..fallbacks];
        string sheet = roots + effects[fallbacks..];
        fallbacks = roots.Length;
        var wrong = new List<string>();
        var first = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(roots, @"(--[a-z0-9-]+):\s*([^;{}]+);"))
        {
            string name = match.Groups[1].Value;
            string value = match.Groups[2].Value.Trim();
            if (Regex.IsMatch(value, "^#[0-9a-fA-F]{6}$"))
            {
                string hex = value.ToLowerInvariant();
                if (!first.TryAdd(hex, name))
                {
                    wrong.Add($"{name} repeats {first[hex]}'s {hex}: write it as var({first[hex]})");
                }
                continue;
            }
            // Anywhere else a colour is written it is a token's var() or a mix of one:
            // no hex of any length inside a gradient or a shadow, and no rgb() or hsl()
            // but the glass's white shares, which the tests read the share off.
            foreach (Match hex in Regex.Matches(value, @"#[0-9a-fA-F]{3,8}\b"))
            {
                wrong.Add($"{name} writes {hex.Value} inside its value: name the colour as a token and use var()");
            }
            foreach (Match colour in Regex.Matches(value, @"\b(?:rgba?|hsla?)\([^)]*\)"))
            {
                if (!Regex.IsMatch(colour.Value, @"^rgba\(\s*255\s*,\s*255\s*,\s*255\s*,\s*[0-9.]+\s*\)$"))
                {
                    wrong.Add($"{name} writes {colour.Value}: mix the tint from its token, color-mix(in srgb, var(--token) N%, transparent)");
                }
            }
        }
        // The fallbacks turn the see-through grounds solid and the blurs off, and do nothing else.
        foreach (Match match in Regex.Matches(sheet[fallbacks..], @"(--[a-z0-9-]+):\s*([^;{}]+);"))
        {
            string value = match.Groups[2].Value.Trim();
            if (value is not ("#ffffff" or "Canvas" or "none") && !value.StartsWith("var(", StringComparison.Ordinal))
            {
                wrong.Add($"the fallbacks give {match.Groups[1].Value} the value {value}: a fallback turns a ground solid (#ffffff, Canvas) or a blur off (none), or points at a token");
            }
        }

        Assert.True(first.Count > 30, $"only {first.Count} colours were read from the sheet");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule twelve, a value written once

    // #region rule thirteen, the operator's look
    /// <summary>
    /// The operator's look is one shared sheet, src/styles/panels.css, drawn
    /// from the tokens (ADR: The glass look, the addendum on the operator's
    /// look): a panel, a card or a tile is .op-glass, so no component sheet
    /// gives one its own ground, border, rule or radius, spaces its capitals
    /// by a number of its own, or rounds a button to anything but a pill.
    /// </summary>
    /// <remarks>The header and the site's own rail are the frame, not panels on it (Steve: "leave the header and page background the same").</remarks>
    private static readonly string[] TheFrame = ["src/app/App.module.css", "src/components/layout/SideNav/SideNav.module.css"];

    /// <summary>A name the scan reads as a panel's that is not one, each with why.</summary>
    private static readonly Dictionary<string, string> NotAPanel = new(StringComparer.Ordinal)
    {
        ["src/components/layout/StoreBar/StoreBar.module.css .bar"] = "the store band under the header is part of the frame, as the header is",
        ["src/components/admin/ActivityCard/ActivityCard.module.css .scannerStrip"] = "the activity card's quiet line of what scanners probed, on the page ground inside the card: a line in a card, not a panel",
    };

    [Fact]
    public void Every_panel_is_the_shared_glass_and_no_sheet_draws_its_own_rule_bracket_or_tracking()
    {
        var wrong = new List<string>();
        var panel = new Regex(@"\.[A-Za-z]*(?:[Pp]anel|[Cc]ard|[Tt]ile|[Hh]ero|[Pp]roofItem|[Ss]trip|[Dd]ialog|\bbar)\b(?![-\w])", RegexOptions.Compiled);
        var own = new Regex(@"(?:^|;)\s*(background|border(?:-top)?|border-radius|box-shadow)\s*:", RegexOptions.Compiled);
        int sheets = 0;

        foreach (string path in StyledSource().Where(path => path.EndsWith(".module.css", StringComparison.Ordinal)))
        {
            string relative = Path.GetRelativePath(Root, path).Replace('\\', '/');
            if (TheFrame.Contains(relative))
            {
                continue;
            }
            sheets++;
            string css = WithoutComments(File.ReadAllText(path));
            foreach (Match rule in Regex.Matches(css, @"([^{}@]+)\{([^{}]*)\}"))
            {
                string selector = rule.Groups[1].Value.Trim();
                string body = rule.Groups[2].Value;
                // The last compound of each selector in the list: a panel's own ground, not a thing inside it.
                foreach (string one in selector.Split(','))
                {
                    string last = one.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "";
                    Match named = panel.Match(last);
                    bool state = last.Contains(':', StringComparison.Ordinal) && !last.Contains(":global", StringComparison.Ordinal);
                    if (!named.Success || state || last.Contains("::", StringComparison.Ordinal))
                    {
                        continue;
                    }
                    string key = $"{relative} {named.Value}";
                    Match drawn = own.Match(body);
                    if (drawn.Success && !NotAPanel.ContainsKey(key))
                    {
                        wrong.Add($"{relative} '{one.Trim()}' sets its own {drawn.Groups[1].Value}: a panel, a card or a tile is .op-glass (src/styles/panels.css), which owns the ground, the rule, the brackets and the radius");
                    }
                }
                foreach (Match tracking in Regex.Matches(body, @"letter-spacing:\s*([^;]+);"))
                {
                    string value = tracking.Groups[1].Value.Trim();
                    if (value is "var(--readout-tracking)" or "var(--title-tracking)" or "0" or "normal" or "inherit")
                    {
                        continue;
                    }
                    wrong.Add($"{relative} '{selector}' spaces its letters by {value}: spaced capitals take var(--readout-tracking)");
                }
                if (Regex.IsMatch(selector, @"(^|[\s>+~,])button\b") && Regex.Match(body, @"border-radius:\s*([^;]+);") is { Success: true } radius
                    && radius.Groups[1].Value.Trim() is not ("var(--radius-full)" or "50%"))
                {
                    wrong.Add($"{relative} '{selector}' rounds a button to {radius.Groups[1].Value.Trim()}: every button is a pill, var(--radius-full), or a circle");
                }
            }
        }

        Assert.True(sheets > 15, $"only {sheets} component sheets were read, so this scan is reading the wrong folder");
        Assert.True(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }
    // #endregion rule thirteen, the operator's look

    // #region the square top
    /// <summary>
    /// Square on a desk (ADR: Square on a desk): from 1280 the shared page head stretches its main column and its side
    /// to one line, gives the side's last card the spare height and runs a page's full part under both. The browser
    /// measures the result in square.spec.ts; this holds the sheet that makes it, so the rule cannot leave the sheet
    /// while every page still happens to measure square.
    /// </summary>
    [Fact]
    public void The_page_head_runs_its_full_part_under_both_columns_and_stretches_them_from_1280()
    {
        string sheet = File.ReadAllText(Path.Combine(Root, "src", "components", "shared", "PageHead", "PageHead.module.css"));
        Match wide = Regex.Match(sheet, @"@media \(min-width: 1280px\) \{(?<rules>.*?)\n\}", RegexOptions.Singleline);
        Assert.True(wide.Success, "PageHead.module.css has no rules from 1280");
        string rules = wide.Groups["rules"].Value;
        Assert.Contains("'full full'", rules, StringComparison.Ordinal);
        Assert.Contains("align-self: stretch", rules, StringComparison.Ordinal);
        Assert.Matches(@"\.side > :last-child \{\s*flex: 1 0 auto", rules);
    }

    /// <summary>
    /// A blog post's column fills the content area (ADR: Square on a desk, the addendum on a post's full width): the
    /// blog page's sheet caps nothing but its own box at the landing views' width, and the page head's full part caps
    /// nothing, so a reading width cannot come back as a max-width on the post column.
    /// </summary>
    [Fact]
    public void A_blog_post_column_sets_no_width_cap_of_its_own()
    {
        string blog = File.ReadAllText(Path.Combine(Root, "src", "components", "blog", "BlogPage", "BlogPage.module.css"));
        string[] caps = Regex.Matches(blog, @"max-width:\s*([^;]+);").Select(cap => cap.Groups[1].Value.Trim()).ToArray();
        Assert.Equal(["var(--landing-width)"], caps);
        string head = File.ReadAllText(Path.Combine(Root, "src", "components", "shared", "PageHead", "PageHead.module.css"));
        Match full = Regex.Match(head, @"\n\.full \{(?<body>[^}]*)\}");
        Assert.True(full.Success, "PageHead.module.css has no .full rule");
        Assert.DoesNotContain("max-width", full.Groups["body"].Value, StringComparison.Ordinal);
    }

    /// <summary>
    /// A post open in full reads in a column (ADR: Square on a desk, the addendum on a readable post): from 1280 the
    /// card's text and slides stand in a grid whose first column is held to the reading measure and whose second takes
    /// the rest, and the slides in it are a grid that never scrolls sideways. The card itself still caps nothing, so the
    /// measure lives on the text alone and the card keeps the page's full width.
    /// </summary>
    [Fact]
    public void A_post_open_in_full_holds_its_text_to_the_reading_measure_and_sets_its_slides_beside_it_from_1280()
    {
        string blog = Path.Combine(Root, "src", "components", "blog");
        string card = File.ReadAllText(Path.Combine(blog, "BlogPostCard", "BlogPostCard.module.css"));
        Match wide = Regex.Match(card, @"@media \(min-width: 1280px\) \{(?<rules>.*?)\n\}", RegexOptions.Singleline);
        Assert.True(wide.Success, "BlogPostCard.module.css has no rules from 1280");
        Assert.Matches(@"\.beside \{[^}]*display: grid;[^}]*grid-template-columns: minmax\(0, var\(--measure-read\)\) minmax\(0, 1fr\);", wide.Groups["rules"].Value);
        Assert.Matches(@"--measure-read: 600px;", File.ReadAllText(Path.Combine(Root, "src", "styles", "sizes.css")));
        Assert.DoesNotMatch(@"(?<![-\w])(max-)?width:", Regex.Match(card, @"\n\.card \{(?<body>[^}]*)\}").Groups["body"].Value);

        string slides = File.ReadAllText(Path.Combine(blog, "PostSlides", "PostSlides.module.css"));
        Match beside = Regex.Match(slides, @"@media \(min-width: 1280px\) \{(?<rules>.*?)\n\}", RegexOptions.Singleline);
        Assert.True(beside.Success, "PostSlides.module.css has no rules from 1280");
        Assert.Matches(@"\.beside \.strip \{[^}]*display: grid;[^}]*repeat\(auto-fill, minmax\(200px, 1fr\)\);[^}]*overflow: visible;", beside.Groups["rules"].Value);
    }
    // #endregion the square top
}
