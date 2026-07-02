namespace PropertyViewing.Api.Models;

/// <summary>A user who can sign in and book viewings. Demo password is plain text (see README).</summary>
public record User(string Id, string Email, string Password, string DisplayName);
