using System.Text.RegularExpressions;

namespace JobHunt.Domain.Shared.Postings;

/// <summary>Where a location places a role: in the US, abroad, or nowhere the reader can name.</summary>
public enum Placed
{
    /// <summary>The location names nothing either way: a bare "onsite", "North America", an office the reader does not know, or nothing.</summary>
    Unplaced,

    /// <summary>The location names a US place: the country, a state, a state's code or one of the largest US metros.</summary>
    Us,

    /// <summary>The location names only places abroad: a country or region, a city on the list, or a country's code.</summary>
    Abroad,
}

/// <summary>
/// RULE 76 as amended (item A): a role is abroad only when its location shows it, and every other role is a
/// US role. A location is in the US when it names the country, a state, a US state's code in any form the boards write
/// ("Chicago, IL", "AZ_Mesa_HQ", "IN - Indianapolis", "WI-Fond du Lac") or one of the largest US metros as a bare name
/// ("Chicago", "Raleigh", "Tampa") where no country abroad is named ("Birmingham, UK" is not). It is abroad when it names a country or region abroad, a city on the list (every
/// place abroad the night scan has failed, and the tech cities like them) or a country's code that is no state's
/// ("UK_Southampton_Office", "Toronto, ON"), and names nothing in the US. A state's code that is also the code of the
/// country a named city sits in is that country's ("IN - Jaipur" is India, "Tel Aviv, IL" is Israel, "Berlin, DE" is
/// Germany). A location that lists a US place beside places abroad is a US role: it can be worked from the US place.
/// A region that joins North America to another ("North &amp; South America", "North and Central America") reads as North
/// America, which names nothing either way: a US hire can work it.
/// A location that names nothing either way is abroad only when the posting's own text says where the hire must be and
/// that place is abroad ("based in Canada") and names no US place the same way.
/// </summary>
public static partial class UsPlace
{
    /// <summary>Where the location places the role.</summary>
    /// <param name="location">The location as written.</param>
    public static Placed Of(string? location)
    {
        string where = WithNorthAmerica().Replace((location ?? string.Empty).Replace('_', ' '), "North America").Trim();
        if (where.Length == 0)
        {
            return Placed.Unplaced;
        }
        var explained = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in ForeignCity().Matches(where).SelectMany(m => m.Groups.Values.Skip(1).Where(g => g.Success)))
        {
            explained.Add(group.Name);
        }
        bool country = Abroad().IsMatch(where) || ForeignCode().IsMatch(where);
        bool us = UsWords().IsMatch(where) || UsStateName().IsMatch(where) || (!country && UsMetro().IsMatch(where))
            || Code().Matches(where).Any(m => States.Contains(m.Value) && !explained.Contains(m.Value));
        return us ? Placed.Us : country || explained.Count > 0 ? Placed.Abroad : Placed.Unplaced;
    }

    /// <summary>
    /// True when the posting's text ties the hire to a place abroad ("must reside in Canada", "based in India") and never
    /// ties it to the US the same way. Read only for a location that places nothing.
    /// </summary>
    /// <param name="text">The posting's text.</param>
    public static bool TextSaysAbroad(string? text) =>
        !string.IsNullOrEmpty(text) && TextAbroad().IsMatch(text) && !TextUs().IsMatch(text);

    /// <summary>
    /// True when a board's country field names the US, in any form the boards write it: Lever's code "US", Ashby's
    /// "US", "USA", "U.S.A" or "United States". Empty is not the US: it names nothing.
    /// </summary>
    /// <param name="country">The board's country field as written.</param>
    public static bool IsUsCountry(string? country) => UsCountry().IsMatch((country ?? string.Empty).Trim());

    /// <summary>
    /// A board's country field as the gate reads it: trimmed, and empty when it names no country. Ashby lets a company
    /// write "Remote" there (on "Remote - Global" postings), which says where nobody has to be.
    /// </summary>
    /// <param name="country">The board's country field as written.</param>
    public static string BoardCountry(string? country)
    {
        string named = (country ?? string.Empty).Trim();
        return NoCountry().IsMatch(named) ? string.Empty : named;
    }

    /// <summary>Every US state's code and DC.</summary>
    public static readonly IReadOnlySet<string> States = new HashSet<string>(StringComparer.Ordinal)
    {
        "AL", "AK", "AZ", "AR", "CA", "CO", "CT", "DE", "FL", "GA", "HI", "ID", "IL", "IN", "IA", "KS", "KY", "LA", "ME", "MD", "MA", "MI", "MN", "MS",
        "MO", "MT", "NE", "NV", "NH", "NJ", "NM", "NY", "NC", "ND", "OH", "OK", "OR", "PA", "RI", "SC", "SD", "TN", "TX", "UT", "VT", "VA", "WA", "WV",
        "WI", "WY", "DC",
    };

    private const string Countries = @"Latin America|LATAM|South America|Central America|EMEA|APAC|APJ|Asia( Pacific)?|Southeast Asia|South Asia|East Asia|Central Asia"
        + @"|Europe|EU|Africa|Sub-Saharan Africa|Middle East|MENA|Canada|Mexico|M[eé]xico|Brazil|Brasil|Argentina|Chile|Colombia|Peru|Per[uú]|Uruguay|Paraguay|Bolivia"
        + @"|Ecuador|Venezuela|Costa Rica|Panama|Guatemala|Honduras|El Salvador|Nicaragua|Dominican Republic|Jamaica|India|UK|U\.K\.|United Kingdom|Great Britain"
        + @"|England|Scotland|Wales|Northern Ireland|Ireland|Germany|Deutschland|France|Spain|Espa[nñ]a|Portugal|Italy|Netherlands|Belgium|Luxembourg|Switzerland"
        + @"|Austria|Poland|Romania|Bulgaria|Moldova|Ukraine|Belarus|Serbia|Croatia|Slovenia|Slovakia|Bosnia|Albania|North Macedonia|Montenegro|Kosovo|Czechia"
        + @"|Czech Republic|Hungary|Greece|Cyprus|Malta|Estonia|Latvia|Lithuania|Sweden|Norway|Denmark|Finland|Iceland|Israel|Turkey|T[uü]rkiye|Armenia"
        + @"|Azerbaijan|Kazakhstan|Uzbekistan|United Arab Emirates|UAE|Saudi Arabia|Qatar|Bahrain|Kuwait|Oman|Jordan|Lebanon|Egypt|Morocco|Tunisia|Algeria"
        + @"|South Africa|Nigeria|Ghana|Kenya|Uganda|Rwanda|Tanzania|Ethiopia|Pakistan|Bangladesh|Sri Lanka|Nepal|Philippines|Vietnam|Viet Nam|Indonesia"
        + @"|Malaysia|Thailand|Singapore|Japan|China|Hong Kong|Taiwan|South Korea|Korea|Australia|New Zealand";

    [GeneratedRegex(@"\b(" + Countries + @")\b", RegexOptions.IgnoreCase)]
    private static partial Regex Abroad();

    [GeneratedRegex(@"\b(?:based|located|resid(?:e|es|ing|ent)|liv(?:e|ing)|work(?:ing)? from|hir(?:e|ing)|eligible to work)\s+(?:in|out of|within|from)\s+(?:the\s+)?(?:" + Countries + @")\b", RegexOptions.IgnoreCase)]
    private static partial Regex TextAbroad();

    [GeneratedRegex(@"\b(?:based|located|resid(?:e|es|ing|ent)|liv(?:e|ing)|work(?:ing)? from|hir(?:e|ing)|eligible to work)\s+(?:in|out of|within|from)\s+(?:the\s+)?(?:US|U\.S\.|USA|United States|continental US)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TextUs();

    [GeneratedRegex(@"\b(United States|USA|U\.S\.A?\.?)(?![A-Za-z])|\bUS\b|\bBay Area\b|\bNew York City\b|\bNYC\b|\bWashington,? D\.?C\.?", RegexOptions.IgnoreCase)]
    private static partial Regex UsWords();

    [GeneratedRegex(@"\bNorth\s*(?:&|and|\+|/)\s*(?:South|Central|Latin)\s+America\b", RegexOptions.IgnoreCase)]
    private static partial Regex WithNorthAmerica();

    [GeneratedRegex(@"^(?:U\.?S\.?(?:A\.?)?|United States(?: of America)?)$", RegexOptions.IgnoreCase)]
    private static partial Regex UsCountry();

    [GeneratedRegex(@"^(?:remote|global|anywhere|worldwide|international|virtual|n/?a|none|other)$", RegexOptions.IgnoreCase)]
    private static partial Regex NoCountry();

    [GeneratedRegex(@"\b(Alabama|Alaska|Arizona|Arkansas|California|Colorado|Connecticut|Delaware|Florida|Georgia|Hawaii|Idaho|Illinois|Indiana|Iowa|Kansas|Kentucky|Louisiana|Maine|Maryland|Massachusetts|Michigan|Minnesota|Mississippi|Missouri|Montana|Nebraska|Nevada|New Hampshire|New Jersey|New Mexico|New York|North Carolina|North Dakota|Ohio|Oklahoma|Oregon|Pennsylvania|Rhode Island|South Carolina|South Dakota|Tennessee|Tennesee|Texas|Utah|Vermont|Virginia|Washington|West Virginia|Wisconsin|Wyoming)\b")]
    private static partial Regex UsStateName();

    /// <summary>The principal cities of the 100 largest US metros, and the suburbs the boards write for their offices.</summary>
    [GeneratedRegex(@"\b(New York|Manhattan|Brooklyn|Los Angeles|Chicago|Dallas|Fort Worth|Houston|Philadelphia|Miami|Atlanta|Boston|Phoenix|San Francisco|South San Francisco|Oakland"
        + @"|Riverside|Detroit|Seattle|Minneapolis|St\.? Paul|Saint Paul|San Diego|Tampa|Denver|Baltimore|St\.? Louis|Saint Louis|Orlando|Charlotte|San Antonio|Portland|Sacramento"
        + @"|Pittsburgh|Austin|Las Vegas|Cincinnati|Kansas City|Columbus|Indianapolis|Cleveland|San Jose|Nashville|Virginia Beach|Providence|Jacksonville|Milwaukee"
        + @"|Raleigh|Oklahoma City|Memphis|Richmond|Louisville|New Orleans|Salt Lake City|Hartford|Buffalo|Birmingham|Rochester|Grand Rapids|Tucson|Honolulu|Tulsa"
        + @"|Fresno|Worcester|Omaha|Bridgeport|Greenville|Albuquerque|Bakersfield|Albany|Knoxville|El Paso|Baton Rouge|McAllen|New Haven|Allentown|Oxnard|(?<!British )Columbia"
        + @"|Sarasota|Dayton|Charleston|Greensboro|Stockton|Cape Coral|Boise|Colorado Springs|Little Rock|Lakeland|Akron|Des Moines|Springfield|Ogden|Poughkeepsie"
        + @"|Winston-Salem|Syracuse|Provo|Toledo|Wichita|Durham|Augusta|Palm Bay|Madison|Harrisburg|Chattanooga|Spokane|Scranton|Lancaster|Modesto|Jackson"
        + @"|Palo Alto|Mountain View|Sunnyvale|Santa Clara|Menlo Park|Redwood City|San Mateo|Cupertino|Irvine|Santa Monica|Culver City|Pasadena|Burbank|Bellevue"
        + @"|Redmond|Kirkland|Plano|Frisco|Irving|Arlington|Reston|McLean|Herndon|Tysons|Bethesda|Jersey City|Hoboken|Boulder|Scottsdale|Tempe|Mesa|Chandler"
        + @"|Bentonville|Chapel Hill|Ann Arbor|Lehi|Sterling|Greenwich|Bowie|Maumee|Fond du Lac|Naperville|Bloomington|Sun Prairie|Lakeville|Mankato)\b", RegexOptions.IgnoreCase)]
    private static partial Regex UsMetro();

    /// <summary>The cities and provinces abroad, grouped by the country's code, so a state's code that is that country's code counts for the country.</summary>
    [GeneratedRegex(@"\b(?:(?<IN>Pune|Jaipur|Noida|Gurgaon|Gurugram|Bangalore|Bengaluru|Hyderabad|Mumbai|Delhi|New Delhi|Chennai|Kolkata|Ahmedabad|Chandigarh|Coimbatore|Kochi|Indore|Mysore|Thiruvananthapuram|Karnataka|Maharashtra|Telangana|Tamil Nadu|Haryana|Kerala|Gujarat|Rajasthan|Uttar Pradesh)"
        + @"|(?<CA>Toronto|Montreal|Montr[eé]al|Vancouver|Ottawa|Calgary|Edmonton|Winnipeg|Quebec|Qu[eé]bec|Halifax|Mississauga|Waterloo, Ontario|Ontario|British Columbia|Alberta|Nova Scotia|Manitoba|Saskatchewan|New Brunswick|Newfoundland)"
        + @"|(?<GB>London|Manchester|Leeds|Cardiff|Brighton|Milton Keynes|Southampton|Edinburgh|Glasgow|Belfast|Bristol|Liverpool|Nottingham|Sheffield|Newcastle upon Tyne|Reading, UK)"
        + @"|(?<IE>Dublin|Cork|Galway|Limerick)|(?<DE>Berlin|Munich|M[uü]nchen|Hamburg|Frankfurt|Stuttgart|Cologne|K[oö]ln|D[uü]sseldorf|Dresden|Kassel|Leipzig)"
        + @"|(?<FR>Paris|Lyon|Toulouse|Marseille|Nantes|Lille|Bordeaux|Grenoble|Crolles)|(?<ES>Madrid|Barcelona|Valencia|Bilbao|M[aá]laga|Seville|Sevilla)"
        + @"|(?<PT>Lisbon|Lisboa|Porto|Braga)|(?<NL>Amsterdam|Rotterdam|Utrecht|Eindhoven|The Hague|Almere)|(?<BE>Brussels|Antwerp|Ghent|Leuven)"
        + @"|(?<CH>Zurich|Z[uü]rich|Geneva|Basel|Lausanne)|(?<AT>Vienna|Wien|Graz)|(?<PL>Warsaw|Krak[oó]w|Krakow|Wroc[lł]aw|Gda[nń]sk|Pozna[nń]|[LŁ][oó]d[zź])"
        + @"|(?<CZ>Prague|Praha|Brno)|(?<HU>Budapest)|(?<SK>Bratislava)|(?<RO>Bucharest|Timi[sș]oara|Cluj|Ia[sș]i)|(?<BG>Sofia|Plovdiv)|(?<UA>Kyiv|Kiev|Lviv|Kharkiv|Odesa|Odessa)"
        + @"|(?<RS>Belgrade|Novi Sad)|(?<HR>Zagreb)|(?<EE>Tallinn)|(?<LV>Riga)|(?<LT>Vilnius|Kaunas)|(?<SE>Stockholm|Gothenburg|Malm[oö])|(?<NO>Oslo)"
        + @"|(?<DK>Copenhagen|Aarhus)|(?<FI>Helsinki|Espoo|Tampere)|(?<IT>Milan|Milano|Rome|Roma|Turin|Torino|Baranzate)|(?<GR>Athens)|(?<CY>Limassol|Nicosia)"
        + @"|(?<IL>Tel Aviv|Raanana|Ra'anana|Herzliya|Haifa|Jerusalem|Kiryat Gat|Petah Tikva)|(?<TR>Istanbul|Ankara)|(?<AE>Dubai|Abu Dhabi)|(?<SA>Riyadh)|(?<QA>Doha)"
        + @"|(?<EG>Cairo)|(?<ZA>Cape Town|Johannesburg|Durban|Pretoria)|(?<NG>Lagos|Abuja|Ibadan|Oyo|Osun|Ondo State)|(?<GH>Accra|Kumasi|Cape Coast|Hohoe)"
        + @"|(?<KE>Nairobi)|(?<UG>Kampala)|(?<RW>Kigali)|(?<PK>Karachi|Lahore|Islamabad)|(?<BD>Dhaka)|(?<LK>Colombo)|(?<PH>Manila|Cebu|Taguig|Makati)"
        + @"|(?<MY>Kuala Lumpur|Penang)|(?<SG>Singapore)|(?<TH>Bangkok)|(?<VN>Ho Chi Minh|Hanoi)|(?<ID>Jakarta)|(?<JP>Tokyo|Osaka|Kyoto|Yokohama|Kawasaki)"
        + @"|(?<KR>Seoul|Busan|Hwaseong|Icheon|Pyeongtaek)|(?<TW>Taipei|Hsinchu|Taichung|Tainan|Kaohsiung|Taoyuan)|(?<CN>Beijing|Shanghai|Shenzhen|Hangzhou|Guangzhou|Chengdu|Wuxi|Wuhan|Qingdao|Dongguan)"
        + @"|(?<HK>Kowloon)|(?<AU>Sydney|Melbourne|Brisbane|Perth|Adelaide|Canberra)|(?<NZ>Auckland|Wellington|Christchurch|Whangarei|Napier|Dunedin)"
        + @"|(?<MX>Mexico City|Ciudad de M[eé]xico|CDMX|Guadalajara|Monterrey|Tijuana|Quer[eé]taro)|(?<BR>S[aã]o Paulo|Rio de Janeiro|Campinas|Belo Horizonte|Curitiba|Florian[oó]polis|Recife|Porto Alegre)"
        + @"|(?<CO>Bogot[aá]|Medell[ií]n|Cali|Barranquilla)|(?<AR>Buenos Aires|Rosario)|(?<CL>Santiago de Chile)|(?<PE>Lima)|(?<UY>Montevideo)|(?<EC>Quito)|(?<BO>Cochabamba|La Paz|Santa Cruz de la Sierra)"
        + @"|(?<CR>San Jos[eé], Costa Rica|Heredia)|(?<GT>Guatemala City)|(?<PA>Panama City, Panama))\b", RegexOptions.IgnoreCase)]
    private static partial Regex ForeignCity();

    /// <summary>A country's or a Canadian province's code that is no US state's, standing alone in capitals.</summary>
    [GeneratedRegex(@"(?<![A-Za-z])(GB|UK|FR|ES|PT|IT|NL|BE|CH|AT|PL|RO|BG|UA|RS|HR|CZ|HU|GR|CY|EE|LV|LT|SE|NO|DK|FI|IE|TR|AE|EG|ZA|NG|KE|PK|PH|VN|MY|TH|SG|JP|CN|HK|TW|KR|AU|NZ|MX|BR|CL|PE|UY|CR|GT|EC|BO|VE|BC|AB|ON|QC|NS|MB|SK|NB)(?![A-Za-z])")]
    private static partial Regex ForeignCode();

    [GeneratedRegex(@"(?<![A-Za-z])[A-Z]{2}(?![A-Za-z])")]
    private static partial Regex Code();
}
