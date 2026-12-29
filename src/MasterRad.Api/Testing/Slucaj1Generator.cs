using MasterRad.Api.Models;

namespace MasterRad.Api.Testing;

/// <summary>
/// Invents students and places for the Case 1 tests. The same arguments always give the same records, so both
/// databases can be filled with equal data. Generated keys follow a pattern of their own: a real identity number
/// cannot start with 9, and a postal code does not start with GEN. That is how the data is found and deleted later.
/// </summary>
public static class Slucaj1Generator
{
    public const string MbRegex = "^9[0-9]{12}$";
    public const string PttRegex = "^GEN[0-9]{7}$";

    private static readonly string[] Imena =
    [
        "Ana", "Marko", "Jelena", "Nikola", "Milica", "Stefan", "Đorđe", "Živana", "Luka", "Teodora",
        "Miloš", "Katarina", "Uroš", "Ivana", "Čedomir", "Sanja", "Filip", "Tamara", "Vuk", "Dušica"
    ];

    private static readonly string[] Prezimena =
    [
        "Jovanović", "Petrović", "Nikolić", "Marković", "Đorđević", "Stojanović", "Ilić", "Stanković", "Pavlović",
        "Milošević", "Živković", "Tomić", "Kostić", "Šarić", "Čolić", "Ristić", "Lazić", "Savić", "Popović", "Hadžić"
    ];

    private static readonly string[] Mesta =
        ["Beograd", "Novi Sad", "Niš", "Čačak", "Kragujevac", "Subotica", "Užice", "Šabac", "Valjevo", "Zaječar"];

    public static string Mb(long number) => $"9{number:D12}";

    public static long Number(string mb) => long.Parse(mb.AsSpan(1));

    public static IEnumerable<Mesto> GenerateMesta(int count)
    {
        for (var i = 1; i <= count; i++)
        {
            yield return new Mesto(PttBroj(i), $"{Mesta[i % Mesta.Length]} {i}", $"G{i % 10_000:D4}");
        }
    }

    /// <param name="first">Number of the first student; the others follow without gaps.</param>
    /// <param name="mestaCount">Students are spread evenly over this many generated places.</param>
    public static IEnumerable<Student> GenerateStudenti(long first, int count, int mestaCount)
    {
        var random = new Random((int)(first % int.MaxValue));

        for (var number = first; number < first + count; number++)
        {
            yield return new Student(
                Mb(number),
                $"{2000 + number / 10_000 % 100}/{number % 10_000:D4}",
                Imena[random.Next(Imena.Length)],
                Prezimena[random.Next(Prezimena.Length)],
                $"Ulica {random.Next(1, 500)}/{random.Next(1, 100)}",
                PttBroj(random.Next(1, mestaCount + 1)),
                random.Next(10) == 0 ? null : PttBroj(random.Next(1, mestaCount + 1))); // 10% unknown
        }
    }

    private static string PttBroj(int number) => $"GEN{number:D7}";
}
