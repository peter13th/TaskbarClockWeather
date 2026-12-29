using System.Text;
using TaskbarClockWeather.Models;

namespace TaskbarClockWeather.Services;

public static class BelarusianCityNames
{
    private const string RegMensk = "Mensk";
    private const string RegMenskaja = "Menskaja vobl.";
    private const string RegBierascie = "Bierasciejskaja vobl.";
    private const string RegViciebsk = "Viciebskaja vobl.";
    private const string RegHarodnia = "Harodzienskaja vobl.";
    private const string RegHomiel = "Homielskaja vobl.";
    private const string RegMahilou = "Mahilouskaja vobl.";

    private sealed record ByCityEntry(
        string Name,
        string Admin1,
        double Latitude,
        double Longitude,
        string[] Aliases)
    {
        public CityInfo ToCityInfo() => new()
        {
            Name = Name,
            Admin1 = Admin1,
            Country = "Belarus",
            Latitude = Latitude,
            Longitude = Longitude,
            Timezone = "Europe/Minsk"
        };
    }

    private static readonly ByCityEntry[] Catalog =
    [
        new("Mensk", RegMensk, 53.9006, 27.5590, ["minsk", "mensk", "минск", "мінск", "менск"]),
        new("Polacak", RegViciebsk, 55.4879, 28.7856, ["polotsk", "polatsk", "polacak", "полоцк", "полацк"]),
        new("Navapolacak", RegViciebsk, 55.5318, 28.5987, ["novopolotsk", "navapolatsk", "navapolacak", "новополоцк", "наваполацк"]),
        new("Baranavicy", RegBierascie, 53.1327, 26.0139, ["baranovichi", "baranavichy", "baranavicy", "барановичи", "баранавічы"]),
        new("Bierascie", RegBierascie, 52.0976, 23.7341, ["brest", "berestye", "bierascie", "брест", "брэст", "берасце"]),
        new("Harodnia", RegHarodnia, 53.6884, 23.8258, ["grodno", "hrodna", "harodnia", "horadnia", "гродно", "гродна", "гародня"]),
        new("Viciebsk", RegViciebsk, 55.1904, 30.2049, ["vitebsk", "viciebsk", "витебск", "віцебск"]),
        new("Homiel", RegHomiel, 52.4345, 30.9754, ["gomel", "homyel", "homiel", "гомель"]),
        new("Mahilou", RegMahilou, 53.8981, 30.3325, ["mogilev", "mahilyow", "mahilou", "могилев", "могилёв", "магілёў"]),
        new("Babrujsk", RegMahilou, 53.1384, 29.2214, ["bobruysk", "babruysk", "babrujsk", "бобруйск", "бабруйск"]),
        new("Pinsk", RegBierascie, 52.1229, 26.0951, ["pinsk", "пинск", "пінск"]),
        new("Vorsa", RegViciebsk, 54.5081, 30.4172, ["orsha", "vorsha", "vorsa", "орша", "ворша"]),
        new("Mazyr", RegHomiel, 52.0495, 29.2456, ["mozyr", "mazyr", "мозырь", "мазыр"]),
        new("Barysau", RegMenskaja, 54.2279, 28.5050, ["borisov", "barysaw", "barysau", "борисов", "барысаў"]),
        new("Salihorsk", RegMenskaja, 52.7876, 27.5415, ["soligorsk", "salihorsk", "солигорск", "салігорск"]),
        new("Lida", RegHarodnia, 53.8833, 25.2997, ["lida", "лида", "ліда"]),
        new("Maladziecna", RegMenskaja, 54.3167, 26.8500, ["molodechno", "maladziechna", "maladziecna", "молодечно", "маладзечна"]),
        new("Slucak", RegMenskaja, 53.0274, 27.5597, ["slutsk", "sluck", "slucak", "слуцк", "слуцак"]),
        new("Zlobin", RegHomiel, 52.8926, 30.0240, ["zhlobin", "zlobin", "жлобин", "жлобін"]),
        new("Svetlahorsk", RegHomiel, 52.6329, 29.7389, ["svetlogorsk", "svietlahorsk", "svetlahorsk", "светлогорск", "светлагорск"]),
        new("Recyca", RegHomiel, 52.3617, 30.3916, ["rechitsa", "rechytsa", "recyca", "речица", "рэчыца"]),
        new("Kobryn", RegBierascie, 52.2138, 24.3564, ["kobrin", "kobryn", "кобрин", "кобрын"]),
        new("Slonim", RegHarodnia, 53.0869, 25.3163, ["slonim", "слоним", "слонім"]),
        new("Vaukavysk", RegHarodnia, 53.1561, 24.4513, ["volkovysk", "vawkavysk", "vaukavysk", "волковыск", "ваўкавыск"]),
        new("Kalinkavicy", RegHomiel, 52.1324, 29.3258, ["kalinkovichi", "kalinkavichy", "kalinkavicy", "калинковичи", "калінкавічы"]),
        new("Smarhon", RegHarodnia, 54.4798, 26.3957, ["smorgon", "smarhon", "сморгонь", "смаргонь"]),
        new("Rahacou", RegHomiel, 53.0934, 30.0496, ["rogachev", "rahachow", "rahacou", "рогачев", "рогачёв", "рагачоў"]),
        new("Zodzina", RegMenskaja, 54.0972, 28.3125, ["zhodino", "zhodzina", "zodzina", "жодино", "жодзіна"]),
        new("Niasviz", RegMenskaja, 53.2229, 26.6836, ["nesvizh", "nyasvizh", "niasviz", "несвиж", "нясвіж"]),
        new("Navahrudak", RegHarodnia, 53.5942, 25.8191, ["novogrudok", "navahrudak", "новогрудок", "навагрудак"]),
        new("Braslau", RegViciebsk, 55.6376, 27.0320, ["braslav", "braslaw", "braslau", "браслав", "браслаў"]),
        new("Hlybokaje", RegViciebsk, 55.1384, 27.6905, ["glubokoye", "hlybokaye", "hlybokaje", "глубокое", "глыбокае"]),
        new("Pastavy", RegViciebsk, 55.1168, 26.8326, ["postavy", "pastavy", "поставы", "паставы"]),
        new("Lepiel", RegViciebsk, 54.8814, 28.6990, ["lepel", "lepiel", "лепель"]),
        new("Horki", RegMahilou, 54.2862, 30.9863, ["gorki", "horki", "горки", "горкі"]),
        new("Asipovicy", RegMahilou, 53.3011, 28.6386, ["osipovichi", "asipovichy", "asipovicy", "осиповичи", "асіповічы"]),
        new("Krycau", RegMahilou, 53.7130, 31.7170, ["krichev", "krychaw", "krycau", "кричев", "крычаў"]),
        new("Bychau", RegMahilou, 53.5210, 30.2454, ["bykhov", "bykhaw", "bychau", "быхов", "быхаў"]),
        new("Biaroza", RegBierascie, 52.5314, 24.9786, ["bereza", "byaroza", "biaroza", "береза", "берёза", "бяроза"]),
        new("Pruzany", RegBierascie, 52.5561, 24.4572, ["pruzhany", "pruzany", "пружаны"]),
        new("Luniniec", RegBierascie, 52.2481, 26.8047, ["luninets", "luninyets", "luniniec", "лунинец", "лунінец"]),
        new("Ivacevicy", RegBierascie, 52.7090, 25.3401, ["ivatsevichi", "ivatsevichy", "ivacevicy", "ивацевичи", "івацэвічы"]),
        new("Drahicyn", RegBierascie, 52.1872, 25.1597, ["drogichin", "drahichyn", "drahicyn", "дрогичин", "драгічын"]),
        new("Stolin", RegBierascie, 51.8911, 26.8460, ["stolin", "столин", "столін"]),
        new("Zaslauje", RegMenskaja, 54.0058, 27.2916, ["zaslavl", "zaslawye", "zaslauje", "заславль", "заслаўе"]),
        new("Fanipal", RegMenskaja, 53.7495, 27.3333, ["fanipol", "fanipal", "фаниполь", "фаніпаль"]),
        new("Dziarzynsk", RegMenskaja, 53.6832, 27.1380, ["dzerzhinsk", "dzyarzhynsk", "dziarzynsk", "дзержинск", "дзяржынск", "kojdanau"]),
        new("Vilejka", RegMenskaja, 54.4914, 26.9111, ["vileyka", "vilejka", "вилейка", "вілейка"]),
        new("Staubcy", RegMenskaja, 53.4803, 26.7433, ["stolbtsy", "stawbtsy", "staubcy", "столбцы", "стоўбцы"]),
        new("Mir", RegHarodnia, 53.4526, 26.4622, ["mir", "мир", "мір"]),
        new("Mscislau", RegMahilou, 54.0185, 31.7217, ["mstislavl", "mstislaw", "mscislau", "мстиславль", "мсціслаў"]),
        new("Sklou", RegMahilou, 54.2131, 30.2877, ["shklov", "shklow", "sklou", "шклов", "склоў"]),
        new("Dobrus", RegHomiel, 52.4089, 31.3237, ["dobrush", "dobrus", "добруш"]),
        new("Zytkavicy", RegHomiel, 52.2168, 27.8561, ["zhitkovichi", "zhytkavichy", "zytkavicy", "житковичи", "жыткавічы"]),
        new("Astraviec", RegHarodnia, 54.6138, 25.9553, ["ostrovec", "ostrovets", "astravyets", "astraviec", "островец", "астравец"]),
        new("Asmjany", RegHarodnia, 54.4222, 25.9361, ["oshmyany", "ashmyany", "asmjany", "ошмяны", "ашмяны"]),
        new("Hancavicy", RegBierascie, 52.7592, 26.4306, ["gantsevichi", "hantsavichy", "hancavicy", "ганцевичи", "ганцавічы"]),
        new("Liachavicy", RegBierascie, 53.0389, 26.2656, ["lyakhovichi", "lyakhavichy", "liachavicy", "ляховичи", "ляхавічы"]),
        new("Mikasavicy", RegBierascie, 52.2225, 27.4754, ["mikashevichi", "mikashevichy", "mikasavicy", "микашевичи", "мікашэвічы"]),
        new("Zabinka", RegBierascie, 52.1981, 24.0117, ["zhabinka", "zabinka", "жабинка", "жабінка"])
    ];

    public static List<CityInfo> FindLocalMatches(string query)
    {
        var q = query.Trim().ToLowerInvariant();
        if (q.Length < 2)
            return [];

        return Catalog
            .Select(entry => (Entry: entry, Score: ScoreMatch(entry, q)))
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Entry.Name, StringComparer.OrdinalIgnoreCase)
            .Take(8)
            .Select(x => x.Entry.ToCityInfo())
            .ToList();
    }

    public static CityInfo NormalizeIfBelarusian(CityInfo city, string? countryCode)
    {
        var isBelarus = string.Equals(countryCode, "BY", StringComparison.OrdinalIgnoreCase)
            || string.Equals(city.Country, "Belarus", StringComparison.OrdinalIgnoreCase);

        if (!isBelarus)
            return city;

        // Match by coordinate proximity first.
        var byCoords = Catalog
            .Select(entry => (Entry: entry, Dist: Math.Abs(entry.Latitude - city.Latitude) + Math.Abs(entry.Longitude - city.Longitude)))
            .Where(x => x.Dist < 0.12)
            .OrderBy(x => x.Dist)
            .FirstOrDefault();

        if (byCoords.Entry is not null)
        {
            return new CityInfo
            {
                Name = byCoords.Entry.Name,
                Admin1 = byCoords.Entry.Admin1,
                Country = "Belarus",
                Latitude = city.Latitude,
                Longitude = city.Longitude,
                Timezone = string.IsNullOrWhiteSpace(city.Timezone) ? "Europe/Minsk" : city.Timezone
            };
        }

        // Fallback match by name / alias.
        var lowerName = city.Name.Trim().ToLowerInvariant();
        var byName = Catalog.FirstOrDefault(e =>
            string.Equals(e.Name, lowerName, StringComparison.OrdinalIgnoreCase)
            || e.Aliases.Any(a => string.Equals(a, lowerName, StringComparison.OrdinalIgnoreCase)));

        if (byName is not null)
        {
            return new CityInfo
            {
                Name = byName.Name,
                Admin1 = byName.Admin1,
                Country = "Belarus",
                Latitude = city.Latitude,
                Longitude = city.Longitude,
                Timezone = string.IsNullOrWhiteSpace(city.Timezone) ? "Europe/Minsk" : city.Timezone
            };
        }

        return new CityInfo
        {
            Name = TransliterateBelarusianToLatin(city.Name),
            Admin1 = NormalizeRegion(city.Admin1),
            Country = "Belarus",
            Latitude = city.Latitude,
            Longitude = city.Longitude,
            Timezone = string.IsNullOrWhiteSpace(city.Timezone) ? "Europe/Minsk" : city.Timezone
        };
    }

    private static string? NormalizeRegion(string? admin1)
    {
        if (string.IsNullOrWhiteSpace(admin1))
            return admin1;

        var lower = admin1.ToLowerInvariant();
        if (lower.Contains("minsk city") || lower == "minsk" || lower.Contains("мінск"))
            return RegMensk;
        if (lower.Contains("minsk"))
            return RegMenskaja;
        if (lower.Contains("brest") || lower.Contains("брэст"))
            return RegBierascie;
        if (lower.Contains("vitebsk") || lower.Contains("віцебск"))
            return RegViciebsk;
        if (lower.Contains("grodn") || lower.Contains("hrodn") || lower.Contains("гродн"))
            return RegHarodnia;
        if (lower.Contains("hom") || lower.Contains("gomel") || lower.Contains("гомел"))
            return RegHomiel;
        if (lower.Contains("mogil") || lower.Contains("mahil") || lower.Contains("магіл"))
            return RegMahilou;

        return TransliterateBelarusianToLatin(admin1);
    }

    public static string TransliterateBelarusianToLatin(string text)
    {
        if (string.IsNullOrEmpty(text))
            return text;

        var sb = new StringBuilder(text.Length * 2);
        foreach (var ch in text)
        {
            sb.Append(ch switch
            {
                'А' => "A", 'а' => "a",
                'Б' => "B", 'б' => "b",
                'В' => "V", 'в' => "v",
                'Г' => "H", 'г' => "h",
                'Д' => "D", 'д' => "d",
                'Е' => "Ie", 'е' => "ie",
                'Ё' => "Io", 'ё' => "io",
                'Ж' => "Z", 'ж' => "z",
                'З' => "Z", 'з' => "z",
                'І' => "I", 'і' => "i",
                'И' => "I", 'и' => "i",
                'Й' => "J", 'й' => "j",
                'К' => "K", 'к' => "k",
                'Л' => "L", 'л' => "l",
                'М' => "M", 'м' => "m",
                'Н' => "N", 'н' => "n",
                'О' => "O", 'о' => "o",
                'П' => "P", 'п' => "p",
                'Р' => "R", 'р' => "r",
                'С' => "S", 'с' => "s",
                'Т' => "T", 'т' => "t",
                'У' => "U", 'у' => "u",
                'Ў' => "U", 'ў' => "u",
                'Ф' => "F", 'ф' => "f",
                'Х' => "Ch", 'х' => "ch",
                'Ц' => "C", 'ц' => "c",
                'Ч' => "C", 'ч' => "c",
                'Ш' => "S", 'ш' => "s",
                'Ы' => "Y", 'ы' => "y",
                'Ь' => "", 'ь' => "",
                'Э' => "E", 'э' => "e",
                'Ю' => "Iu", 'ю' => "iu",
                'Я' => "Ia", 'я' => "ia",
                '’' or '\'' => "",
                _ => ch.ToString()
            });
        }
        return sb.ToString();
    }

    private static int ScoreMatch(ByCityEntry entry, string q)
    {
        if (string.Equals(entry.Name, q, StringComparison.OrdinalIgnoreCase))
            return 100;
        if (entry.Aliases.Any(a => string.Equals(a, q, StringComparison.Ordinal)))
            return 95;
        if (entry.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            return 80;
        if (entry.Aliases.Any(a => a.StartsWith(q, StringComparison.Ordinal)))
            return 75;
        if (entry.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
            return 50;
        if (entry.Aliases.Any(a => a.Contains(q, StringComparison.Ordinal)))
            return 45;
        return 0;
    }
}
