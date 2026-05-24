namespace BionicProReports.Models;

public class YandexProfile
{
    public string YandexId { get; set; } = "";
    public string Email { get; set; } = "";
    public string RealName { get; set; } = "";
    public string Login { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class YandexProfileRequest
{
    public string YandexId { get; set; } = "";
    public string Email { get; set; } = "";
    public string RealName { get; set; } = "";
    public string Login { get; set; } = "";
}
