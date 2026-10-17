namespace JuniorHub.Infrastructure.Email;

internal static class EmailAddresses
{
    /// <summary>"mohammed.yasser@juniorhub.demo" → "m***@juniorhub.demo": students are minors, so full addresses stay out of the logs.</summary>
    public static string Mask(string address)
    {
        var at = address.IndexOf('@');
        return at <= 0 ? "***" : $"{address[0]}***{address[at..]}";
    }
}
