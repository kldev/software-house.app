namespace SoftHouse.People.Documents;

/// <summary>How far the account of a person at the identity provider is.</summary>
public enum AccountState
{
    /// <summary>Somebody else takes care of it: a demo account, or a provider this system does not manage.</summary>
    External = 0,

    /// <summary>The provider does not have the last change yet.</summary>
    Pending = 1,

    /// <summary>The same at the provider as here.</summary>
    Ready = 2,

    /// <summary>The provider does not accept it, as when the e-mail is another account's. Changing the person tries again.</summary>
    Refused = 3,
}
