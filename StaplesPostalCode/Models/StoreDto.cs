using System.Text.Json;

namespace StaplesPostalCode.Models;

/// <summary>
/// DTO representing a Staples store location
/// </summary>
public class StoreDto
{
    /// <summary>
    /// Store number (e.g., "25")
    /// </summary>
    public string StoreNumber { get; set; } = string.Empty;

    /// <summary>
    /// Complete store address
    /// </summary>
    public string FullAddress { get; set; } = string.Empty;

    /// <summary>
    /// Store phone number
    /// </summary>
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// Store specialities (e.g., "Staples", "Print Shop")
    /// </summary>
    public IEnumerable<string>? Specialities { get; set; }

    /// <summary>
    /// Primary operating hours
    /// </summary>
    public object? PrimaryHours { get; set; }
}
