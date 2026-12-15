namespace Motorix.Modules.Marketplace.Dtos;

/// <summary>نموذج تواصل مُخزَّن في PublicShares.ContactsJson.</summary>
public sealed record ContactSubmission(string Name, string Phone, string Message, DateTime SubmittedAt);
