namespace SoftHouse.Web.Session;

/// <summary>There is no session to take a token from: signed out, revoked, or left alone for too long.</summary>
public sealed class SessionEndedException() : Exception("The session has ended.");
