
using TheYard.Application.Features.Blog;

namespace TheYard.Tests;

/// <summary>
/// The connect and the reconnect (ADR: LinkedIn posting through the self-serve API), with LinkedIn played by a script:
/// the keyed connect pins the account and can always re-pin; the public link keeps a token only for the pinned account
/// and keeps nothing for anybody else; the state is used once and lives ten minutes; a pin needs its cookie.
/// </summary>
public sealed class LinkedInConnectTests
{
    private static (StartLinkedInConnectHandler Start, FinishLinkedInConnectHandler Finish) Handlers(LinkedInKit kit) =>
        (new StartLinkedInConnectHandler(kit.Store, kit.Tools), new FinishLinkedInConnectHandler(kit.Store, kit.LinkedIn, kit.Tools));

    private static string StateOf(string authorize) =>
        Uri.UnescapeDataString(authorize.Split('&').Single(part => part.StartsWith("state=", StringComparison.Ordinal))["state=".Length..]);

    [Fact]
    public async Task A_keyed_connect_pins_the_account_seals_the_token_and_checks_the_carousel_once()
    {
        var kit = new LinkedInKit(origin: "https://theyard.stevenstout.biz");
        var start = new StartLinkedInConnectHandler(kit.Store, kit.Tools);
        var finish = new FinishLinkedInConnectHandler(kit.Store, kit.LinkedIn, kit.Tools);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "theyard.stevenstout.biz"), CancellationToken.None);
        Assert.StartsWith("https://www.linkedin.com/oauth/v2/authorization?response_type=code&client_id=client-id&redirect_uri=https%3A%2F%2Ftheyard.stevenstout.biz%2Fapi%2Flinkedin%2Fcallback", begun.Authorize, StringComparison.Ordinal);
        Assert.EndsWith("&scope=openid%20profile%20w_member_social", begun.Authorize, StringComparison.Ordinal);
        Assert.NotNull(begun.Cookie);

        string back = await finish.HandleAsync(new FinishLinkedInConnectCommand("the-code", StateOf(begun.Authorize!), null, begun.Cookie), CancellationToken.None);
        Assert.Equal("https://theyard.stevenstout.biz/?view=admin&card=linkedin&linkedin=ok", back);
        var kept = (await kit.Store.ConnectionAsync(CancellationToken.None))!;
        Assert.Equal(("sub-steve", "Steven W. Stout", true), (kept.OwnerSub, kept.OwnerName, kept.DocumentsAllowed));
        Assert.Equal(LinkedInKit.Monday.AddSeconds(5184000), kept.ExpiresAt);
        Assert.Equal("the-test-token", kit.Tools.Seal.Open(kept.SealedToken, kept.Nonce));
        Assert.DoesNotContain("the-test-token", System.Text.Encoding.UTF8.GetString(kept.SealedToken!), StringComparison.Ordinal);
        Assert.Equal(["token", "userinfo", "initializeUpload"], kit.LinkedIn.Calls);
    }

    [Theory]
    [InlineData(403, false)]
    [InlineData(401, false)]
    [InlineData(500, null)]
    public async Task The_carousel_check_reads_a_refusal_as_refused_and_anything_else_as_not_checked(int status, bool? allowed)
    {
        var kit = new LinkedInKit();
        kit.LinkedIn.Slot = new LinkedInAnswer<LinkedInUploadSlot>(null, status);
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "localhost"), CancellationToken.None);
        await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(begun.Authorize!), null, begun.Cookie), CancellationToken.None);
        Assert.Equal(allowed, (await kit.Store.ConnectionAsync(CancellationToken.None))!.DocumentsAllowed);
    }

    [Fact]
    public async Task The_key_can_always_re_pin_a_new_account()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync(commentRoute: "rest");
        kit.LinkedIn.Member = new(new LinkedInMember("sub-new-app", "Steven W. Stout"), 200);
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "localhost"), CancellationToken.None);
        Assert.EndsWith("linkedin=ok", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(begun.Authorize!), null, begun.Cookie), CancellationToken.None), StringComparison.Ordinal);
        var kept = (await kit.Store.ConnectionAsync(CancellationToken.None))!;
        Assert.Equal("sub-new-app", kept.OwnerSub);
        Assert.Null(kept.CommentRoute);
    }

    [Fact]
    public async Task The_public_link_renews_the_pinned_account_with_no_cookie()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync(commentRoute: "v2");
        kit.Clock.Now = LinkedInKit.Monday.AddDays(52);
        kit.LinkedIn.Token = new(new LinkedInToken("the-renewed-token", 5184000, LinkedInApi.Scopes), 200);
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(false, "anything"), CancellationToken.None);
        Assert.Null(begun.Cookie);
        Assert.EndsWith("linkedin=ok", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(begun.Authorize!), null, null), CancellationToken.None), StringComparison.Ordinal);
        var kept = (await kit.Store.ConnectionAsync(CancellationToken.None))!;
        Assert.Equal(("the-renewed-token", "v2"), (kit.Tools.Seal.Open(kept.SealedToken, kept.Nonce), kept.CommentRoute));
        Assert.Equal(LinkedInKit.Monday.AddDays(112), kept.ExpiresAt);
    }

    [Fact]
    public async Task Another_account_on_the_public_link_is_told_so_and_nothing_is_kept()
    {
        var kit = new LinkedInKit();
        await kit.ConnectAsync();
        var before = await kit.Store.ConnectionAsync(CancellationToken.None);
        kit.LinkedIn.Member = new(new LinkedInMember("sub-somebody-else", "Somebody Else"), 200);
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(false, "x"), CancellationToken.None);
        Assert.Equal("/?view=admin&card=linkedin&linkedin=wrong_account", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(begun.Authorize!), null, null), CancellationToken.None));
        Assert.Same(before, await kit.Store.ConnectionAsync(CancellationToken.None));
        Assert.DoesNotContain("initializeUpload", kit.LinkedIn.Calls);
    }

    [Fact]
    public async Task The_public_link_before_any_pin_and_before_set_up_goes_straight_back_with_its_reason()
    {
        var (start, _) = Handlers(new LinkedInKit());
        Assert.Equal("/?view=admin&card=linkedin&linkedin=error&reason=first_connect", (await start.HandleAsync(new StartLinkedInConnectCommand(false, "x"), CancellationToken.None)).ReturnTo);
        var (notSet, _) = Handlers(new LinkedInKit(setUp: false));
        Assert.Equal("/?view=admin&card=linkedin&linkedin=error&reason=not_set_up", (await notSet.HandleAsync(new StartLinkedInConnectCommand(false, "x"), CancellationToken.None)).ReturnTo);
        Assert.Equal("The LinkedIn app is not set up yet.", (await notSet.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None)).Refused);
    }

    [Fact]
    public async Task The_keyed_connect_on_the_site_s_other_name_says_where_to_connect_from()
    {
        var kit = new LinkedInKit(origin: "https://theyard.stevenstout.biz");
        var refused = await new StartLinkedInConnectHandler(kit.Store, kit.Tools).HandleAsync(new StartLinkedInConnectCommand(true, "theyard-cosmos.stevenstout.biz"), CancellationToken.None);
        Assert.Equal("Connect from https://theyard.stevenstout.biz.", refused.Refused);
        Assert.Null(refused.Authorize);
    }

    [Fact]
    public async Task A_pin_without_its_cookie_or_with_another_is_a_state_error_and_keeps_nothing()
    {
        var kit = new LinkedInKit();
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None);
        Assert.EndsWith("linkedin=error&reason=state", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(begun.Authorize!), null, null), CancellationToken.None), StringComparison.Ordinal);
        var again = await start.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None);
        Assert.EndsWith("reason=state", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(again.Authorize!), null, "a-made-up-cookie"), CancellationToken.None), StringComparison.Ordinal);
        Assert.Null(await kit.Store.ConnectionAsync(CancellationToken.None));
        Assert.Empty(kit.LinkedIn.Calls);
    }

    [Fact]
    public async Task A_state_is_used_once_and_dies_after_ten_minutes()
    {
        var kit = new LinkedInKit();
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None);
        string state = StateOf(begun.Authorize!);
        Assert.EndsWith("linkedin=ok", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", state, null, begun.Cookie), CancellationToken.None), StringComparison.Ordinal);
        Assert.EndsWith("reason=state", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", state, null, begun.Cookie), CancellationToken.None), StringComparison.Ordinal);

        var stale = await start.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None);
        kit.Clock.Now = kit.Clock.Now.AddMinutes(11);
        Assert.EndsWith("reason=state", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(stale.Authorize!), null, stale.Cookie), CancellationToken.None), StringComparison.Ordinal);
        Assert.EndsWith("reason=state", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", "made-up", null, null), CancellationToken.None), StringComparison.Ordinal);
        Assert.EndsWith("reason=state", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", null, null, null), CancellationToken.None), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("user_cancelled_login", "denied")]
    [InlineData("user_cancelled_authorize", "denied")]
    [InlineData("access_denied", "linkedin")]
    public async Task LinkedIn_s_errors_come_back_as_reasons_and_keep_nothing(string error, string reason)
    {
        var kit = new LinkedInKit();
        var (start, finish) = Handlers(kit);
        var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None);
        Assert.EndsWith("reason=" + reason, await finish.HandleAsync(new FinishLinkedInConnectCommand(null, StateOf(begun.Authorize!), error, begun.Cookie), CancellationToken.None), StringComparison.Ordinal);
        Assert.Null(await kit.Store.ConnectionAsync(CancellationToken.None));
    }

    [Fact]
    public async Task A_failed_token_or_userinfo_call_is_a_linkedin_error_and_keeps_nothing()
    {
        foreach (var script in new Action<ScriptedLinkedIn>[] { s => s.Token = new(null, 400), s => s.Member = new(null, 0, Error: "timeout") })
        {
            var kit = new LinkedInKit();
            script(kit.LinkedIn);
            var (start, finish) = Handlers(kit);
            var begun = await start.HandleAsync(new StartLinkedInConnectCommand(true, "x"), CancellationToken.None);
            Assert.EndsWith("reason=linkedin", await finish.HandleAsync(new FinishLinkedInConnectCommand("code", StateOf(begun.Authorize!), null, begun.Cookie), CancellationToken.None), StringComparison.Ordinal);
            Assert.Null(await kit.Store.ConnectionAsync(CancellationToken.None));
        }
    }
}
