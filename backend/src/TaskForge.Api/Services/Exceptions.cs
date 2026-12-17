namespace TaskForge.Api.Services;

/// <summary>404 — kaynak bulunamadı veya erişilemiyor (izolasyon için tercih edilen).</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

/// <summary>403 — kimlik doğrulandı ama yetki yok.</summary>
public class ForbiddenAccessException : Exception
{
    public ForbiddenAccessException(string message) : base(message) { }
}

/// <summary>409 — çakışma (duplicate kayıt, circular bağımlılık vb.).</summary>
public class ConflictException : Exception
{
    public ConflictException(string message) : base(message) { }
}

/// <summary>400 — iş kuralı ihlali.</summary>
public class BadRequestException : Exception
{
    public BadRequestException(string message) : base(message) { }
}