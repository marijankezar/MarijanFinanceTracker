namespace MarijanFinanceTracker.Models;

public class Bilanz
{
    public int Jahr { get; set; }
    public int? Monat { get; set; }

    public decimal GesamtEinnahmen { get; set; }
    public decimal GesamtAusgaben { get; set; }
    public decimal Saldo => GesamtEinnahmen - GesamtAusgaben;

    public string Zeitraum => Monat.HasValue
        ? $"{Monat:D2}/{Jahr}"
        : $"{Jahr}";

    public string SaldoFormatiert => $"{Saldo:F2} €";
    public bool IsPositiv => Saldo >= 0;
}
