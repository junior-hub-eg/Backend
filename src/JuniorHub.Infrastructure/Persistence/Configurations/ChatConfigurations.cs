using JuniorHub.Domain.Chat;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace JuniorHub.Infrastructure.Persistence.Configurations;

// The one chat of every dashboard (27 Oct 2026). People, squads and classes have no foreign key here, like the chats it
// replaces: a squad or account removed by the demo reset does not block on its conversations.

internal sealed class ConversationConfiguration : IEntityTypeConfiguration<Conversation>
{
    public void Configure(EntityTypeBuilder<Conversation> builder)
    {
        builder.Property(x => x.Title).HasMaxLength(Conversation.TitleMaxLength);
        builder.Property(x => x.DirectKey).HasMaxLength(80);
        builder.HasIndex(x => x.DirectKey).IsUnique().HasFilter("[DirectKey] IS NOT NULL");
        builder.HasIndex(x => x.SquadId).IsUnique().HasFilter("[SquadId] IS NOT NULL");
        builder.HasIndex(x => x.ClassId).IsUnique().HasFilter("[ClassId] IS NOT NULL");
        builder.HasIndex(x => x.SupportUserId).IsUnique().HasFilter("[SupportUserId] IS NOT NULL");
        builder.HasIndex(x => x.Audience).IsUnique().HasFilter("[Audience] IS NOT NULL");
        builder.HasIndex(x => new { x.Kind, x.LastMessageUtc });
    }
}

internal sealed class ConversationMemberConfiguration : IEntityTypeConfiguration<ConversationMember>
{
    public void Configure(EntityTypeBuilder<ConversationMember> builder)
    {
        builder.Ignore(x => x.IsActive);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId);
        builder.HasIndex(x => new { x.ConversationId, x.UserId }).IsUnique();
        builder.HasIndex(x => new { x.UserId, x.LeftUtc });
    }
}

internal sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessage>
{
    public void Configure(EntityTypeBuilder<ChatMessage> builder)
    {
        builder.Property(x => x.Text).HasMaxLength(ChatMessage.TextMaxLength);
        builder.Property(x => x.StickerCode).HasMaxLength(ChatMessage.StickerMaxLength);
        builder.HasOne<Conversation>().WithMany().HasForeignKey(x => x.ConversationId);
        builder.HasIndex(x => new { x.ConversationId, x.CreatedUtc });
        builder.HasIndex(x => new { x.SenderId, x.CreatedUtc });
    }
}

internal sealed class ChatAttachmentConfiguration : IEntityTypeConfiguration<ChatAttachment>
{
    public void Configure(EntityTypeBuilder<ChatAttachment> builder)
    {
        builder.Property(x => x.FileName).HasMaxLength(ChatAttachment.FileNameMaxLength);
        builder.Property(x => x.ContentType).HasMaxLength(120);
        builder.Property(x => x.StoragePath).HasMaxLength(300);
        builder.HasOne<ChatMessage>().WithMany().HasForeignKey(x => x.MessageId);
        builder.HasIndex(x => x.MessageId);
    }
}

internal sealed class ChatReportConfiguration : IEntityTypeConfiguration<ChatReport>
{
    public void Configure(EntityTypeBuilder<ChatReport> builder)
    {
        builder.Property(x => x.Reason).HasMaxLength(ChatReport.ReasonMaxLength);
        builder.HasOne<ChatMessage>().WithMany().HasForeignKey(x => x.MessageId);
        builder.HasIndex(x => new { x.ResolvedUtc, x.CreatedUtc });
    }
}
