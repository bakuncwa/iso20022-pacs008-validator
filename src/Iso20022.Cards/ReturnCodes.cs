namespace Iso20022.Cards;

/// <summary>Who produced the result: the issuer (bank) or the gateway.</summary>
public enum OutcomeClass
{
    Approved,
    BankDecline,
    GatewayError,
    Risk,
    Validation,
    Other,
}

/// <summary>Result-code classes of the gateway's dotted return codes (e.g. 800.100.151).</summary>
public static class ReturnCodes
{
    public static OutcomeClass Classify(string returnCode)
    {
        ArgumentNullException.ThrowIfNull(returnCode);
        return returnCode switch
        {
            _ when returnCode.StartsWith("000.", StringComparison.Ordinal) => OutcomeClass.Approved,
            _ when returnCode.StartsWith("800.100.", StringComparison.Ordinal) => OutcomeClass.BankDecline,
            _ when returnCode.StartsWith("900.", StringComparison.Ordinal) => OutcomeClass.GatewayError,
            _ when returnCode.StartsWith("100.390.", StringComparison.Ordinal) || returnCode.StartsWith("100.380.", StringComparison.Ordinal)
                || returnCode.StartsWith("800.400.", StringComparison.Ordinal) => OutcomeClass.Risk,
            _ when returnCode.StartsWith("100.", StringComparison.Ordinal) => OutcomeClass.Validation,
            _ => OutcomeClass.Other,
        };
    }
}
