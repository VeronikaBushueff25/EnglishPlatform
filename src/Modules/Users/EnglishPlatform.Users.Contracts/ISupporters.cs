namespace EnglishPlatform.Users.Contracts;

/// <summary>Кто из пользователей отметил, что поддержал проект (для списка пользователей в админке).</summary>
public interface ISupporters
{
    /// <summary>Те из <paramref name="userIds"/>, кто поддержал проект.</summary>
    Task<IReadOnlySet<Guid>> WhichAsync(IReadOnlyCollection<Guid> userIds, CancellationToken cancellationToken);

    /// <summary>Все, кто поддержал (для фильтра «Поддержали»).</summary>
    Task<IReadOnlyList<Guid>> AllAsync(CancellationToken cancellationToken);
}
