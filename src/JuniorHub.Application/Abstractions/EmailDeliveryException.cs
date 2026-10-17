namespace JuniorHub.Application.Abstractions;

/// <summary>An email could not be handed to the mail server. The Api answers 503 so the student can try again.</summary>
public sealed class EmailDeliveryException(string message, Exception? inner = null) : Exception(message, inner);
