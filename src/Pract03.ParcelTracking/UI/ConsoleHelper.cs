using System.Globalization;

namespace Pract03.ParcelTracking.UI;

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

    /// <summary>
    /// Зчитує додатне число типу decimal через decimal.TryParse (підтримує крапку і кому).
    /// </summary>
    public static decimal ReadPositiveDecimal(string prompt)
    {
        while (true)
        {
            Console.Write(prompt);
            string? input = Console.ReadLine();

            if (!string.IsNullOrWhiteSpace(input))
            {
                string normalized = input.Trim().Replace(',', '.');
                if (decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal value)
                    && value > 0)
                {
                    return value;
                }
            }

            PrintError("Введіть коректне додатне число (наприклад: 2 або 3.5).");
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

            PrintError("Значення не може бути порожнім.");
        }
    }
}