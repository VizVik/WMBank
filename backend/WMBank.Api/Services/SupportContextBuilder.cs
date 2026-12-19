using System.Text.RegularExpressions;
using WMBank.Api.DTOs;
using WMBank.Api.Models;

namespace WMBank.Api.Services;

public static class SupportContextBuilder
{
    // Fictional WMBank policies. No external regulations or decision deadlines.
    private static readonly Policy Escalate = new("WM-ESC", "Ask for missing context and escalate unresolved issues to the appropriate team. Never request secrets.");
    private static readonly Policy Review = new("WM-REVIEW", "Check application status with the review team. Never promise approval or a completion date.");
    private static readonly Policy Verification = new("WM-KYC", "Pending proof awaits officer verification. Check progress without asking for files in chat.");
    private static readonly Policy Replacement = new("WM-PROOF", "Rejected proofs must be replaced in the application when editable.");
    private static readonly Policy Correction = new("WM-FIX", "Follow correction instructions in application history, save changes and resubmit.");
    private static readonly Policy Products = new("WM-PRODUCT", "Refer to the product catalog for savings, card and loan options. Do not offer financial advice.");
    private static readonly Policy Access = new("WM-ACCESS", "Check profile fields or sign-in email. Never request a password. Escalate persistent access issues.");

    private static readonly Regex Sensitive = new(
        @"https?://\S+|[\w.+-]+@[\w.-]+|(?:AKIA|ASIA)[A-Z0-9]{16}|\b[A-Z]{5}\d{4}[A-Z]\b|(?:\+?\d[\s().-]*){7,}|\b[A-Z0-9_/-]{18,}\b|(?:account|id|pan|aadhaar|ssn)\s*(?:number|no\.?)?[\s:#=-]+[\w-]*\d[\w-]*",
        RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);
    private static readonly Regex Secret = new(
        @"\b(password|passcode|bearer|cookie|secret|authorization|api[ _-]?key|token|otp|private key|credentials?)\b",
        RegexOptions.IgnoreCase | RegexOptions.NonBacktracking);

    public static string Redact(string text) => Secret.IsMatch(text) ? "[sensitive message withheld]"
        : Sensitive.Replace(text, "[redacted]");

    public static SupportContext Build(SupportTicket ticket, CaseContext? application, int limit)
    {
        var policies = new List<Policy>();
        if (application?.Status == ApplicationStatus.NeedsCorrection) policies.Add(Correction);
        if (application?.Status is ApplicationStatus.Approved or ApplicationStatus.Rejected)
            policies.Add(new Policy("WM-FINAL", "Refer to the recorded final decision and timeline. Escalate questions without promising a reversal."));
        else
        {
            if (application?.Proofs.Any(p => p.Status == VerificationStatus.Rejected) == true) policies.Add(Replacement);
            if (ticket.Category == TicketCategory.KycDocuments ||
                application?.Status is ApplicationStatus.Submitted or ApplicationStatus.UnderReview &&
                application.Proofs.Any(p => p.Status == VerificationStatus.Pending)) policies.Add(Verification);
            if (ticket.Category == TicketCategory.ApplicationStatus) policies.Add(Review);
        }
        if (ticket.Category == TicketCategory.ProductInformation) policies.Add(Products);
        if (ticket.Category == TicketCategory.ProfileAndAccount) policies.Add(Access);
        policies.Add(Escalate);

        var messages = new List<ConversationText>();
        var remaining = Math.Clamp(limit, 500, 8000);
        foreach (var message in ticket.Messages.OrderByDescending(m => m.Id).Take(8))
        {
            var text = Redact(message.Body);
            var length = Math.Min(remaining, text.Length);
            var author = message.SenderUserId == ticket.CustomerId ? "Customer" : "Agent";
            messages.Add(new ConversationText(author, text[..length]));
            remaining -= length;
            if (remaining == 0) break;
        }
        messages.Reverse();
        return new SupportContext(ticket.Category.ToString(), application?.Product, application?.Status.ToString(),
            application?.Proofs.Select(p => $"{p.Type}: {p.Status}").ToArray() ?? [],
            policies.ToArray(), Redact(ticket.Subject), messages.ToArray());
    }
}
