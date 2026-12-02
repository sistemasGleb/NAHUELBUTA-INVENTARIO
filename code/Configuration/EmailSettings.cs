namespace glebNehuelbutaInventario.Configuration;

public class EmailSettings
{
    public const string SectionName = "EmailSettings";

    public bool Enabled { get; set; } = true;
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public bool UseSsl { get; set; } = false;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string SenderName { get; set; } = "Servicio Inventario";
    public string SenderEmail { get; set; } = string.Empty;
    public string SubjectPrefix { get; set; } = "[Inventario YouBIM]";
    public List<string> Recipients { get; set; } = [];
}
