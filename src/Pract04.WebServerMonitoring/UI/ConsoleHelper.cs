namespace Pract04.WebServerMonitoring.UI;

/// <summary>
/// Допоміжні методи консольного вводу/виводу та валідації через TryParse.
/// </summary>
public static class ConsoleHelper
{
    public static void PrintHeader(string title)
    {
        string border = new('=', title.Length + 8);
        Console.WriteLine();
        Console.ForegroundColor = ConsoleColor.Cyan;
        Console.WriteLine(border);
        Console.WriteLine($"    {title}");
        Console.WriteLine(border);
        Console.ResetColor();
    }

    public static void PrintSuccess(string message)
    {
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine(message);
        Console.ResetColor();
    }

    public static void PrintWarning(string message)
    {
        Console.ForegroundColor = ConsoleColor.Yellow;
        Console.WriteLine(message);
        Console.ResetColor();
    }

    public static void PrintError(string message)
    {
        Console.ForegroundColor = ConsoleColor.Red;
        Console.WriteLine($"[Помилка] {message}");
        Console.ResetColor();
    }

    public static int ReadIntInRange(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (int.TryParse(input?.Trim(), out int value) && value >= min && value <= max)
            {
                return value;
            }

            PrintError($"Введіть ціле число від {min} до {max}.");
        }
    }

    public static string ReadNonEmptyString(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                return input.Trim();
            }

            PrintError("Рядок не може бути порожнім.");
        }
    }

    public static string ReadStringOrDefault(string prompt, string defaultValue)
    {
        Console.Write(prompt);
        string? input = Console.ReadLine();
        return string.IsNullOrWhiteSpace(input) ? defaultValue : input.Trim();
    }
}