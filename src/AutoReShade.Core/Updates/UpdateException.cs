namespace AutoReShade.Core.Updates;

/// <summary>An update could not be installed; the message is meant for the user.</summary>
public sealed class UpdateException(string message, Exception? inner = null) : Exception(message, inner);
