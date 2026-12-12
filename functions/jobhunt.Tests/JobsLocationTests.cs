using JobHunt.Domain.Shared.Postings;
using Xunit;

namespace JobHunt.Functions.Tests;

/// <summary>
/// RULE 76 check 1 and its amendment of 30 November (item A) read at the location gate itself (JobsGates.LocationFailure
/// and UsPlace): a US role passes whatever its location line says, and a role fails only when its location places it
/// abroad. The first two theories take their locations and stances verbatim from the 30 November scan's FAILED section
/// (J:\nightly\jobs-candidates-2026-11-30.tsv), where each one failed on location alone. The board's own country
/// field is read through the scan's own path, one test a board shape: Lever's country code, Ashby's addressCountry on
/// the posting and its secondary locations, and Greenhouse, which has none.
/// </summary>
public sealed class JobsLocationTests
{
    private static Candidate Role(string location, string stance, string text = "") =>
        new("feed:greenhouse", "Acme", "Principal Software Engineer", "https://boards.greenhouse.io/acme/jobs/1", "greenhouse", null, location, stance, 220_000, "feed", text);

    private static (string Remote, string? Failed) Gate(Candidate c)
    {
        string remote = JobsGates.RemoteRead(c);
        return (remote, JobsGates.LocationFailure(remote, c.Location, c.Text, c.Country));
    }

    /// <summary>A board's JSON through the scan's own read and row, to the role the picker reads back from the row.</summary>
    private static IReadOnlyList<Candidate> Scanned(string kind, string json) =>
        [.. PublicBoardReader.Read(kind, json).Select(board => BoardScan.Of(kind, "acme", board)).Select(p =>
            new Candidate("feed:" + kind, "Acme", p.Title, p.Url, kind, null, p.Location, p.RemoteStance, 220_000, "feed", p.Text) { Country = p.Country ?? "" })];

    [Theory]
    [InlineData("Chicago", "Unknown", "not remote: Chicago")]
    [InlineData("Chicago Office", "Unknown", "not remote: Chicago Office")]
    [InlineData("San Francisco", "Hybrid", "hybrid: San Francisco")]
    [InlineData("AZ_Mesa_HQ", "Unknown", "not remote: AZ_Mesa_HQ")]
    [InlineData("AZ_Phoenix_Office", "Unknown", "not remote: AZ_Phoenix_Office")]
    [InlineData("Raleigh", "Hybrid", "hybrid: Raleigh")]
    [InlineData("Denver", "Hybrid", "hybrid: Denver")]
    [InlineData("Tampa", "Hybrid", "hybrid: Tampa")]
    [InlineData("", "Onsite", "onsite")]
    [InlineData("", "Unknown", "not remote")]
    [InlineData("North America", "Unknown", "not remote: North America")]
    [InlineData("Chicago", "Onsite", "onsite: Chicago")]
    [InlineData("California_Remote", "Unknown", "remote")]
    public void A_US_role_the_30_November_scan_failed_on_location_alone_passes_and_names_its_place(string location, string stance, string remote)
    {
        var (read, failed) = Gate(Role(location, stance));
        Assert.Equal(remote, read);
        Assert.Null(failed);
    }

    [Theory]
    [InlineData("Singapore", "Unknown")]
    [InlineData("London", "Unknown")]
    [InlineData("Montreal", "Hybrid")]
    [InlineData("Toronto", "Hybrid")]
    [InlineData("Peru", "Unknown")]
    [InlineData("Kuala Lumpur", "Unknown")]
    [InlineData("India - Pune", "Unknown")]
    [InlineData("IN - Jaipur", "Unknown")]
    [InlineData("Mexico City", "Unknown")]
    [InlineData("Costa Rica", "Unknown")]
    public void A_role_abroad_the_30_November_scan_failed_still_fails_as_outside_the_US(string location, string stance) =>
        Assert.Equal("outside the US: " + location, Gate(Role(location, stance)).Failed);

    [Theory]
    [InlineData("onsite", "Austin, TX (Hybrid)")]
    [InlineData("onsite", "Denver, co")]
    [InlineData("onsite", "Columbus, Ohio")]
    [InlineData("onsite", "New York City")]
    [InlineData("onsite", "NYC")]
    [InlineData("onsite", "Bay Area")]
    [InlineData("onsite", "Washington, D.C.")]
    [InlineData("onsite", "Chicago, IL, USA")]
    [InlineData("onsite", "Kansas City, Missouri, United States")]
    [InlineData("onsite", "Paris, TX")]
    [InlineData("onsite", "London, KY")]
    [InlineData("onsite", "Charlotte, NC - Ballantyne")]
    [InlineData("onsite", "Berkeley")]
    [InlineData("hybrid: Chicago, IL", "Chicago, IL")]
    [InlineData("hybrid: Seattle, Washington", "Seattle, Washington")]
    [InlineData("hybrid: IN - Indianapolis", "IN - Indianapolis")]
    [InlineData("hybrid: Toronto; Chicago", "Toronto; Chicago")]
    [InlineData("St. Louis hybrid, 1 day", "St. Louis, MO")]
    [InlineData("hybrid, days unknown", "Clayton, MO")]
    [InlineData("remote", "")]
    [InlineData("remote", "Remote")]
    [InlineData("remote", "US Remote")]
    [InlineData("remote", "Remote, US")]
    [InlineData("remote", "Remote, United States")]
    [InlineData("remote", "San Francisco, CA (Remote)")]
    [InlineData("remote", "Anywhere (Remote)")]
    [InlineData("remote", "Remote - US or Canada")]
    [InlineData("remote", "New Mexico (Remote)")]
    [InlineData("remote", "North America")]
    [InlineData("remote", "-North & South America")]
    [InlineData("remote", "North and Central America")]
    public void A_US_place_or_a_remote_role_passes_the_location_gate(string remote, string location) =>
        Assert.Null(JobsGates.LocationFailure(remote, location));

    [Theory]
    [InlineData("onsite", "London, United Kingdom", "outside the US: London, United Kingdom")]
    [InlineData("onsite", "Toronto, ON, Canada", "outside the US: Toronto, ON, Canada")]
    [InlineData("hybrid: Berlin, Germany", "Berlin, Germany", "outside the US: Berlin, Germany")]
    [InlineData("onsite", "  Bangalore, Karnataka, India  ", "outside the US: Bangalore, Karnataka, India")]
    [InlineData("onsite", "Paris", "outside the US: Paris")]
    [InlineData("onsite", "Birmingham, UK", "outside the US: Birmingham, UK")]
    [InlineData("onsite", "Hyderabad, IN", "outside the US: Hyderabad, IN")]
    [InlineData("onsite", "Buenos Aires, Autonomous City of Buenos Aires, Argentina, Bogotá, Bogota D.C., Colombia", "outside the US: Buenos Aires, Autonomous City of Buenos Aires, Argentina, Bogotá, Bogota D.C., Colombia")]
    [InlineData("remote", "Latin America - Remote", "outside the US: Latin America")]
    [InlineData("remote", "Remote - Poland", "outside the US: Poland")]
    [InlineData("remote", "Canada (Remote)", "outside the US: Canada")]
    [InlineData("remote", "Warsaw, Poland", "outside the US: Warsaw, Poland")]
    [InlineData("remote", "Remote | EMEA", "outside the US: EMEA")]
    [InlineData("remote", "LATAM", "outside the US: LATAM")]
    [InlineData("remote", "Remote (UK)", "outside the US: UK")]
    [InlineData("remote", "India - Remote", "outside the US: India")]
    public void A_place_abroad_fails_with_the_place_named(string remote, string location, string failed) =>
        Assert.Equal(failed, JobsGates.LocationFailure(remote, location));

    [Fact]
    public void A_location_that_places_nothing_fails_only_when_the_text_ties_the_hire_abroad()
    {
        Assert.Equal("outside the US: Remoto", Gate(Role("Remoto", "Unknown", "Este puesto es remoto. Candidates must reside in Colombia.")).Failed);
        Assert.Equal("outside the US: the posting's text names the country", Gate(Role("", "Onsite", "This role is based in Canada, at our Ottawa office.")).Failed);
        Assert.Null(Gate(Role("", "Onsite", "Our team is based in the United States and works with peers located in India.")).Failed);
        Assert.Null(Gate(Role("North America", "Unknown", "We sell across North America and Europe.")).Failed);
        Assert.Null(Gate(Role("Remote", "Remote", "Engineers based in India join our standups.")).Failed);
    }

    [Fact]
    public void A_Lever_posting_the_location_cannot_place_fails_when_its_country_code_is_abroad_and_passes_when_it_is_US()
    {
        var roles = Scanned("lever", """[{"id":"1","text":"Staff Engineer","categories":{"location":"Remoto"},"country":"MX","descriptionPlain":"x"},{"id":"2","text":"Staff Engineer","categories":{"location":"Remoto"},"country":"US","descriptionPlain":"x"},{"id":"3","text":"Staff Engineer","categories":{"location":"Remote"},"workplaceType":"remote","country":"IT","descriptionPlain":"x"}]""");
        Assert.Equal(["MX", "US", "IT"], roles.Select(r => r.Country));
        Assert.Equal("outside the US: Remoto (board country MX)", Gate(roles[0]).Failed);
        Assert.Null(Gate(roles[1]).Failed);
        Assert.Equal("outside the US: board country IT", Gate(roles[2]).Failed);
    }

    [Fact]
    public void An_Ashby_posting_reads_its_address_country_and_a_US_secondary_location_makes_it_a_US_posting()
    {
        var roles = Scanned("ashby", """{"jobs":[{"id":"1","title":"Principal Engineer","location":"Virtual","address":{"postalAddress":{"addressCountry":"Brazil"}},"descriptionPlain":"x"},{"id":"2","title":"Principal Engineer","location":"Global","address":{"postalAddress":{"addressCountry":"United Kingdom"}},"secondaryLocations":[{"location":"HQ","address":{"postalAddress":{"addressCountry":"United States"}}}],"descriptionPlain":"x"},{"id":"3","title":"Principal Engineer","location":"All Locations","descriptionPlain":"Engineers based in Canada."},{"id":"4","title":"Staff AI Engineer","location":"Remote - Global","address":{"postalAddress":{"addressCountry":"Remote"}},"descriptionPlain":"x"}]}""");
        Assert.Equal(["Brazil", "United States", "", ""], roles.Select(r => r.Country));
        Assert.Equal("outside the US: Virtual (board country Brazil)", Gate(roles[0]).Failed);
        Assert.Null(Gate(roles[1]).Failed);
        Assert.Equal("outside the US: All Locations", Gate(roles[2]).Failed);
        Assert.Null(Gate(roles[3]).Failed);
    }

    [Fact]
    public void A_Greenhouse_posting_has_no_country_so_an_unplaced_location_reads_as_before()
    {
        var roles = Scanned("greenhouse", """{"jobs":[{"id":1,"title":"Staff Engineer","location":{"name":"Remoto"},"content":"x"}]}""");
        Assert.Equal("", roles[0].Country);
        Assert.Null(Gate(roles[0]).Failed);
    }

    [Theory]
    [InlineData("Chicago", "GB", null)]
    [InlineData("London, United Kingdom", "US", "outside the US: London, United Kingdom")]
    [InlineData("Remoto", "usa", null)]
    [InlineData("Remoto", " United States of America ", null)]
    [InlineData("Remoto", "UK", "outside the US: Remoto (board country UK)")]
    [InlineData("Remoto", "U.S.A", null)]
    [InlineData("Remoto", "Remote", null)]
    [InlineData("Remoto", "Global", null)]
    public void The_board_country_decides_only_where_the_location_places_nothing(string location, string country, string? failed) =>
        Assert.Equal(failed, JobsGates.LocationFailure("not remote: " + location, location, "", country));

    [Theory]
    [InlineData("AZ_Mesa_HQ", Placed.Us)]
    [InlineData("WI-Fond du Lac", Placed.Us)]
    [InlineData("IN_Indianapolis_HQ", Placed.Us)]
    [InlineData("IN - Jaipur", Placed.Abroad)]
    [InlineData("Tel Aviv, IL", Placed.Abroad)]
    [InlineData("Berlin, DE", Placed.Abroad)]
    [InlineData("Valencia, CA", Placed.Us)]
    [InlineData("UK_Southampton_Office", Placed.Abroad)]
    [InlineData("Vancouver, British Columbia", Placed.Abroad)]
    [InlineData("Raleigh; San Francisco; Miami; Austin; Denver", Placed.Us)]
    [InlineData("North America", Placed.Unplaced)]
    [InlineData("Americas", Placed.Unplaced)]
    [InlineData("-North & South America", Placed.Unplaced)]
    [InlineData("North and Latin America", Placed.Unplaced)]
    [InlineData("", Placed.Unplaced)]
    public void UsPlace_reads_state_codes_in_any_form_and_lets_an_Indian_city_win_over_Indiana(string location, Placed placed) =>
        Assert.Equal(placed, UsPlace.Of(location));

    [Fact]
    public void A_remote_role_limited_to_named_states_without_Missouri_keeps_its_own_read()
    {
        string read = JobsGates.NamedStates + "CA, NY";
        Assert.Equal(read, JobsGates.LocationFailure(read, "Remote, US"));
    }

    [Fact]
    public void A_bare_country_whose_posting_never_says_remote_passes_in_the_US_and_fails_abroad()
    {
        Assert.Equal("outside the US: Canada", JobsGates.LocationFailure(JobsGates.CountryOnly, "Canada"));
        Assert.Null(JobsGates.LocationFailure(JobsGates.CountryOnly, "United States"));
    }
}
