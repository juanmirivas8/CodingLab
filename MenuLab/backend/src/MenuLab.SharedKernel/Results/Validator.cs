namespace MenuLab.SharedKernel.Results;

/// <summary>Collects field-level validation messages; turn them into an <see cref="Error"/> with <see cref="ToError"/>.</summary>
public sealed class Validator
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public bool HasErrors => _errors.Count > 0;

    public IReadOnlyDictionary<string, string[]> Errors => _errors.ToDictionary(e => e.Key, e => e.Value.ToArray());

    public Validator Add(string field, string message)
    {
        if (!_errors.TryGetValue(field, out var list))
            _errors[field] = list = [];
        list.Add(message);
        return this;
    }

    public Validator Check(bool condition, string field, string message) => condition ? this : Add(field, message);

    public Validator Required(string? value, string field, int maxLength = 200)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Add(field, "This field is required.");
        return value.Trim().Length > maxLength ? Add(field, $"Must be at most {maxLength} characters.") : this;
    }

    /// <summary>Merges messages from a nested validator, prefixing each field (e.g. <c>location.currency</c>).</summary>
    public Validator Merge(IReadOnlyDictionary<string, string[]> errors, string? prefix = null)
    {
        foreach (var (field, messages) in errors)
            foreach (var message in messages)
                Add(prefix is null ? field : $"{prefix}.{field}", message);
        return this;
    }

    public Error ToError() => Error.Validation(Errors);

    public Result ToResult() => HasErrors ? ToError() : Result.Success();
}
