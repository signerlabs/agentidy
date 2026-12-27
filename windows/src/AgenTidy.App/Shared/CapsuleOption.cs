namespace AgenTidy.App;

public sealed record CapsuleOption<T>(T Value, string Title, int? Count = null);
