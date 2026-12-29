using System.IO.Compression;
using System.Net;
using System.Net.Mail;
using System.Xml.Linq;
using System.ComponentModel.DataAnnotations;

namespace Backend.Services;

public sealed class ContactRequest
{
    [Required, StringLength(150)] public string Name { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(254)] public string Email { get; set; } = string.Empty;
    [Required, StringLength(150)] public string Subject { get; set; } = string.Empty;
    [Required, StringLength(4000, MinimumLength = 10)] public string Message { get; set; } = string.Empty;
    public string? Website { get; set; }
}

public sealed class ContactService(IConfiguration configuration, IWebHostEnvironment environment, ILogger<ContactService> logger)
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private readonly SemaphoreSlim gate = new(1, 1);

    public async Task<string> SubmitAsync(ContactRequest request, CancellationToken cancellationToken)
    {
        var id = Guid.NewGuid().ToString("N");
        var received = DateTime.UtcNow.ToString("O");
        var path = configuration["Contact:WorkbookPath"] ?? Path.Combine(environment.ContentRootPath, "App_Data", "ContactQueries.xlsx");
        await WriteRowAsync(path, id, [id, received, request.Name.Trim(), request.Email.Trim(), request.Subject.Trim(), request.Message.Trim(), "Pending"], cancellationToken);

        var status = "Pending";
        var recipient = configuration["Contact:Recipient"];
        var sender = configuration["Contact:Smtp:Username"];
        var password = configuration["Contact:Smtp:Password"];
        var host = configuration["Contact:Smtp:Host"];
        if (!string.IsNullOrWhiteSpace(recipient) && !string.IsNullOrWhiteSpace(sender) && !string.IsNullOrWhiteSpace(password) && !string.IsNullOrWhiteSpace(host))
        {
            try
            {
                using var mail = new MailMessage(sender, recipient) { Subject = $"AI-Hire contact enquiry: {request.Subject.Replace('\r', ' ').Replace('\n', ' ')}", Body = $"Reference: {id}\nName: {request.Name}\nEmail: {request.Email}\n\n{request.Message}" };
                mail.ReplyToList.Add(new MailAddress(request.Email));
                using var smtp = new SmtpClient(host, configuration.GetValue("Contact:Smtp:Port", 587)) { EnableSsl = true, Credentials = new NetworkCredential(sender, password), Timeout = 15000 };
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                await smtp.SendMailAsync(mail, timeout.Token);
                status = "Sent";
            }
            catch (Exception ex) when (ex is SmtpException or OperationCanceledException or FormatException)
            {
                logger.LogWarning("Contact email delivery failed for reference {Reference}; query is saved.", id);
                status = "Failed";
            }
        }
        else logger.LogWarning("Contact SMTP is not configured; query {Reference} is saved pending delivery.", id);
        await WriteRowAsync(path, id, [id, received, request.Name.Trim(), request.Email.Trim(), request.Subject.Trim(), request.Message.Trim(), status], CancellationToken.None);
        return id;
    }

    private async Task WriteRowAsync(string path, string id, string[] values, CancellationToken cancellationToken)
    {
        await gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            XDocument sheet;
            if (File.Exists(path))
            {
                using var existing = ZipFile.OpenRead(path);
                using var stream = existing.GetEntry("xl/worksheets/sheet1.xml")!.Open();
                sheet = XDocument.Load(stream);
            }
            else sheet = new XDocument(new XElement(Spreadsheet + "worksheet", new XElement(Spreadsheet + "sheetData", Row(1, ["Reference", "Received UTC", "Name", "Email", "Subject", "Message", "Email delivery"]))));
            var data = sheet.Root!.Element(Spreadsheet + "sheetData")!;
            var previous = data.Elements(Spreadsheet + "row").FirstOrDefault(row => row.Elements(Spreadsheet + "c").FirstOrDefault()?.Value == id);
            var number = previous == null ? data.Elements().Count() + 1 : (int)previous.Attribute("r")!;
            if (previous == null) data.Add(Row(number, values));
            else previous.ReplaceWith(Row(number, values));
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var zip = ZipFile.Open(temporary, ZipArchiveMode.Create))
                {
                    Write(zip, "[Content_Types].xml", "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/></Types>");
                    Write(zip, "_rels/.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                    Write(zip, "xl/workbook.xml", "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"Contact Queries\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
                    Write(zip, "xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
                    Write(zip, "xl/worksheets/sheet1.xml", sheet.ToString(SaveOptions.DisableFormatting));
                }
                File.Move(temporary, path, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
        finally { gate.Release(); }
    }

    private static XElement Row(int number, string[] values) => new(Spreadsheet + "row", new XAttribute("r", number), values.Select((value, index) => new XElement(Spreadsheet + "c", new XAttribute("r", $"{(char)('A' + index)}{number}"), new XAttribute("t", "inlineStr"), new XElement(Spreadsheet + "is", new XElement(Spreadsheet + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), value)))));

    private static void Write(ZipArchive zip, string path, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open());
        writer.Write(content);
    }
}
