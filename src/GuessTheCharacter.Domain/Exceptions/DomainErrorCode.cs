namespace GuessTheCharacter.Domain.Exceptions;

public enum DomainErrorCode
{
    InvalidInput,
    InvalidGamePhase,
    SessionNotFound,
    SessionAlreadyEnded,
    CharacterNotFound,
    InvalidCharacterGuess,
    Unauthorized,
    Forbidden,
    RateLimitExceeded,
    OtpInvalid,
    OtpExpired,
    OtpLockedOut,
    UsernameTaken,
    ExternalServiceUnavailable
}
