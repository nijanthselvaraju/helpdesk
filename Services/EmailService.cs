using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace TicketingSystem.API.Services
{
    public class EmailSettings
    {
        public string SmtpHost { get; set; } = "";
        public int SmtpPort { get; set; } = 587;
        public string SenderEmail { get; set; } = "";
        public string SenderName { get; set; } = "";
        public string GmailUser { get; set; } = "";
        public string GmailAppPassword { get; set; } = "";
    }

    public interface IEmailService
    {
        Task SendAsync(string toEmail, string toName, string subject, string htmlBody);
        Task SendTicketCreatedAsync(TicketEmailContext ctx);
        Task SendCommentAddedAsync(TicketEmailContext ctx, string commentMessage, string commenterName);
        Task SendStatusUpdatedAsync(TicketEmailContext ctx, string oldStatus, string newStatus);
        Task SendTechnicianReassignedAsync(TicketEmailContext ctx, string oldTechName, string newTechName);
    }

    public class TicketEmailContext
    {
        public int TicketId { get; set; }
        public string TicketTitle { get; set; } = "";
        public string TicketDescription { get; set; } = "";
        public string Status { get; set; } = "";
        public string Priority { get; set; } = "";
        public string CategoryName { get; set; } = "";
        public string RequesterName { get; set; } = "";
        public string RequesterEmail { get; set; } = "";
        public string TechnicianName { get; set; } = "";
        public string TechnicianEmail { get; set; } = "";
        public string AppBaseUrl { get; set; } = "http://localhost:5245";
    }

    public class EmailService : IEmailService
    {
        private readonly EmailSettings _settings;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration config, ILogger<EmailService> logger)
        {
            _settings = config.GetSection("Email").Get<EmailSettings>() ?? new();
            _logger = logger;
        }

        public async Task SendAsync(string toEmail, string toName, string subject, string htmlBody)
        {
            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(_settings.SenderName, _settings.SenderEmail));
                message.To.Add(new MailboxAddress(toName, toEmail));
                message.Subject = subject;
                message.Body = new TextPart(MimeKit.Text.TextFormat.Html) { Text = htmlBody };

                using var client = new SmtpClient();
                await client.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, SecureSocketOptions.StartTls);
                await client.AuthenticateAsync(_settings.GmailUser, _settings.GmailAppPassword);
                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _logger.LogInformation("Email sent to {Email} - Subject: {Subject}", toEmail, subject);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {Email}", toEmail);
            }
        }

        public async Task SendTicketCreatedAsync(TicketEmailContext ctx)
        {
            var ticketUrl = $"{ctx.AppBaseUrl}/tickets/{ctx.TicketId}";

            // Email to Requester
            if (!string.IsNullOrEmpty(ctx.RequesterEmail))
            {
                var body = BuildEmail(
                    title: "Your ticket has been created",
                    preheader: $"Ticket #{ctx.TicketId} submitted successfully",
                    content: $"""
                        <p>Hi {ctx.RequesterName},</p>
                        <p>Your support ticket has been created and assigned to our team.</p>
                        {TicketCard(ctx)}
                        <p>You will receive updates when the technician responds or the status changes.</p>
                        {ActionButton("View Ticket", ticketUrl)}
                    """,
                    color: "#4f46e5"
                );
                await SendAsync(ctx.RequesterEmail, ctx.RequesterName,
                    $"[Ticket #{ctx.TicketId}] Your ticket has been submitted", body);
            }

            // Email to Technician
            if (!string.IsNullOrEmpty(ctx.TechnicianEmail))
            {
                var body = BuildEmail(
                    title: "A new ticket has been assigned to you",
                    preheader: $"Ticket #{ctx.TicketId} needs your attention",
                    content: $"""
                        <p>Hi {ctx.TechnicianName},</p>
                        <p>A new support ticket has been assigned to you.</p>
                        {TicketCard(ctx)}
                        <p>Please review and respond to the requester as soon as possible.</p>
                        {ActionButton("Open Ticket", ticketUrl)}
                    """,
                    color: "#059669"
                );
                await SendAsync(ctx.TechnicianEmail, ctx.TechnicianName,
                    $"[Ticket #{ctx.TicketId}] New ticket assigned: {ctx.TicketTitle}", body);
            }
        }

        public async Task SendCommentAddedAsync(TicketEmailContext ctx, string commentMessage, string commenterName)
        {
            var ticketUrl = $"{ctx.AppBaseUrl}/tickets/{ctx.TicketId}";
            var commentBox = $"""
                <div style="background:#f8f7ff;border-left:4px solid #7c3aed;padding:12px 16px;border-radius:0 8px 8px 0;margin:16px 0;">
                    <p style="margin:0;font-size:14px;color:#374151;font-style:italic;">"{commentMessage}"</p>
                    <p style="margin:8px 0 0;font-size:12px;color:#9ca3af;">— {commenterName}</p>
                </div>
            """;

            // Notify the OTHER party (if technician replied → notify requester, and vice versa)
            var recipients = new List<(string email, string name, string role)>();

            if (!string.IsNullOrEmpty(ctx.RequesterEmail))
                recipients.Add((ctx.RequesterEmail, ctx.RequesterName, "Requester"));

            if (!string.IsNullOrEmpty(ctx.TechnicianEmail))
                recipients.Add((ctx.TechnicianEmail, ctx.TechnicianName, "Technician"));

            foreach (var (email, name, role) in recipients)
            {
                var body = BuildEmail(
                    title: "New reply on your ticket",
                    preheader: $"Ticket #{ctx.TicketId} has a new reply",
                    content: $"""
                        <p>Hi {name},</p>
                        <p>There is a new reply on ticket <strong>#{ctx.TicketId}: {ctx.TicketTitle}</strong>.</p>
                        {commentBox}
                        {TicketCard(ctx)}
                        {ActionButton("View Conversation", ticketUrl)}
                    """,
                    color: "#7c3aed"
                );
                await SendAsync(email, name,
                    $"[Ticket #{ctx.TicketId}] New reply: {ctx.TicketTitle}", body);
            }
        }

        public async Task SendStatusUpdatedAsync(TicketEmailContext ctx, string oldStatus, string newStatus)
        {
            var ticketUrl = $"{ctx.AppBaseUrl}/tickets/{ctx.TicketId}";
            var statusColor = newStatus switch
            {
                "Closed" => "#16a34a",
                "InProgress" => "#d97706",
                _ => "#dc2626"
            };
            var statusLabel = newStatus switch
            {
                "InProgress" => "In Progress",
                _ => newStatus
            };

            var statusChange = $"""
                <div style="text-align:center;margin:20px 0;">
                    <span style="font-size:13px;color:#6b7280;">Status changed from</span><br>
                    <span style="display:inline-block;padding:6px 16px;background:#f3f4f6;border-radius:20px;font-weight:600;color:#374151;margin:6px 4px;">{oldStatus}</span>
                    <span style="color:#9ca3af;">→</span>
                    <span style="display:inline-block;padding:6px 16px;background:{statusColor}20;border-radius:20px;font-weight:600;color:{statusColor};margin:6px 4px;">{statusLabel}</span>
                </div>
            """;

            var recipients = new List<(string email, string name)>();
            if (!string.IsNullOrEmpty(ctx.RequesterEmail))
                recipients.Add((ctx.RequesterEmail, ctx.RequesterName));
            if (!string.IsNullOrEmpty(ctx.TechnicianEmail))
                recipients.Add((ctx.TechnicianEmail, ctx.TechnicianName));

            foreach (var (email, name) in recipients)
            {
                var body = BuildEmail(
                    title: "Ticket status updated",
                    preheader: $"Ticket #{ctx.TicketId} is now {statusLabel}",
                    content: $"""
                        <p>Hi {name},</p>
                        <p>The status of ticket <strong>#{ctx.TicketId}: {ctx.TicketTitle}</strong> has been updated.</p>
                        {statusChange}
                        {TicketCard(ctx)}
                        {ActionButton("View Ticket", ticketUrl)}
                    """,
                    color: statusColor
                );
                await SendAsync(email, name,
                    $"[Ticket #{ctx.TicketId}] Status updated to {statusLabel}: {ctx.TicketTitle}", body);
            }
        }

        public async Task SendTechnicianReassignedAsync(TicketEmailContext ctx, string oldTechName, string newTechName)
        {
            var ticketUrl = $"{ctx.AppBaseUrl}/tickets/{ctx.TicketId}";

            var reassignBox = $"""
                <div style="background:#fffbeb;border:1px solid #fcd34d;border-radius:8px;padding:12px 16px;margin:16px 0;font-size:14px;">
                    <strong>Reassigned from:</strong> {oldTechName}<br>
                    <strong>Reassigned to:</strong> {newTechName}
                </div>
            """;

            // Notify requester
            if (!string.IsNullOrEmpty(ctx.RequesterEmail))
            {
                var body = BuildEmail(
                    title: "Your ticket has been reassigned",
                    preheader: $"Ticket #{ctx.TicketId} has a new technician",
                    content: $"""
                        <p>Hi {ctx.RequesterName},</p>
                        <p>Your ticket <strong>#{ctx.TicketId}: {ctx.TicketTitle}</strong> has been reassigned to a new technician.</p>
                        {reassignBox}
                        {TicketCard(ctx)}
                        {ActionButton("View Ticket", ticketUrl)}
                    """,
                    color: "#d97706"
                );
                await SendAsync(ctx.RequesterEmail, ctx.RequesterName,
                    $"[Ticket #{ctx.TicketId}] Ticket reassigned: {ctx.TicketTitle}", body);
            }

            // Notify new technician
            if (!string.IsNullOrEmpty(ctx.TechnicianEmail))
            {
                var body = BuildEmail(
                    title: "A ticket has been assigned to you",
                    preheader: $"Ticket #{ctx.TicketId} is now yours",
                    content: $"""
                        <p>Hi {ctx.TechnicianName},</p>
                        <p>Ticket <strong>#{ctx.TicketId}: {ctx.TicketTitle}</strong> has been reassigned to you.</p>
                        {reassignBox}
                        {TicketCard(ctx)}
                        {ActionButton("Open Ticket", ticketUrl)}
                    """,
                    color: "#4f46e5"
                );
                await SendAsync(ctx.TechnicianEmail, ctx.TechnicianName,
                    $"[Ticket #{ctx.TicketId}] Ticket assigned to you: {ctx.TicketTitle}", body);
            }
        }

        // ── HTML Helpers ──────────────────────────────────────────────────────

        private string TicketCard(TicketEmailContext ctx)
        {
            var statusColor = ctx.Status switch
            {
                "Closed" => "#16a34a",
                "InProgress" => "#d97706",
                _ => "#dc2626"
            };
            var statusLabel = ctx.Status == "InProgress" ? "In Progress" : ctx.Status;

            return $"""
                <div style="background:#f8f7ff;border:1px solid #e5e7eb;border-radius:10px;padding:16px;margin:16px 0;font-size:14px;">
                    <table width="100%" cellpadding="0" cellspacing="0">
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;width:120px;">Ticket #</td>
                            <td style="color:#1f2937;font-weight:600;">#{ctx.TicketId}</td>
                        </tr>
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;">Title</td>
                            <td style="color:#1f2937;font-weight:600;">{ctx.TicketTitle}</td>
                        </tr>
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;">Status</td>
                            <td><span style="background:{statusColor}20;color:{statusColor};padding:2px 10px;border-radius:12px;font-size:12px;font-weight:600;">{statusLabel}</span></td>
                        </tr>
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;">Priority</td>
                            <td style="color:#1f2937;">{ctx.Priority}</td>
                        </tr>
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;">Category</td>
                            <td style="color:#1f2937;">{ctx.CategoryName}</td>
                        </tr>
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;">Requester</td>
                            <td style="color:#1f2937;">{ctx.RequesterName}</td>
                        </tr>
                        <tr>
                            <td style="color:#6b7280;padding:4px 0;">Technician</td>
                            <td style="color:#1f2937;">{(string.IsNullOrEmpty(ctx.TechnicianName) ? "Unassigned" : ctx.TechnicianName)}</td>
                        </tr>
                    </table>
                </div>
            """;
        }

        private string ActionButton(string label, string url) => $"""
            <div style="text-align:center;margin:24px 0;">
                <a href="{url}" style="background:linear-gradient(135deg,#4f46e5,#7c3aed);color:white;padding:12px 28px;border-radius:8px;text-decoration:none;font-weight:600;font-size:15px;display:inline-block;">
                    {label} →
                </a>
            </div>
        """;

        private string BuildEmail(string title, string preheader, string content, string color = "#4f46e5") => $"""
            <!DOCTYPE html>
            <html>
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1"></head>
            <body style="margin:0;padding:0;background:#f3f4f6;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;">
                <span style="display:none;max-height:0;overflow:hidden;">{preheader}</span>
                <table width="100%" cellpadding="0" cellspacing="0" style="background:#f3f4f6;padding:40px 16px;">
                    <tr><td align="center">
                        <table width="600" cellpadding="0" cellspacing="0" style="max-width:600px;width:100%;">
                            <!-- Header -->
                            <tr>
                                <td style="background:linear-gradient(135deg,#1e1b4b,{color});padding:28px 32px;border-radius:12px 12px 0 0;text-align:center;">
                                    <p style="margin:0;color:white;font-size:22px;font-weight:700;">🎫 Helpdesk Ticket</p>
                                    <p style="margin:8px 0 0;color:rgba(255,255,255,0.8);font-size:14px;">{title}</p>
                                </td>
                            </tr>
                            <!-- Body -->
                            <tr>
                                <td style="background:white;padding:28px 32px;border-radius:0 0 12px 12px;color:#374151;font-size:15px;line-height:1.6;">
                                    {content}
                                    <hr style="border:none;border-top:1px solid #f3f4f6;margin:24px 0;">
                                    <p style="margin:0;font-size:12px;color:#9ca3af;text-align:center;">
                                        This is an automated notification from Helpdesk Ticket System.<br>
                                        Please do not reply to this email.
                                    </p>
                                </td>
                            </tr>
                        </table>
                    </td></tr>
                </table>
            </body>
            </html>
        """;
    }
}
