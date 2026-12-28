using System.Runtime.CompilerServices;

namespace EmployeeManagement.Helpers;

/// <summary>
/// Real-time validation shown <em>inside</em> a <see cref="ModernInput"/>.
///
/// Attach a validator and the input's frame turns red while it is invalid; the exact error
/// text is drawn in a reserved line inside the input frame as the user types. Save handlers
/// retain their own checks as the final gate. Validation starts on focus, so forms populated
/// programmatically do not flash errors merely because they were opened.
/// </summary>
public static class LiveValidation
{
    private sealed class ValidationState
    {
        public ValidationState(Func<string?> validate) => Validate = validate;
        public Func<string?> Validate { get; }
        public ToolTip ToolTip { get; } = new();
        public bool Touched { get; set; }
    }

    private static readonly ConditionalWeakTable<ModernInput, ValidationState> States = new();

    /// <summary>
    /// Attaches <paramref name="validate"/> to <paramref name="input"/>. The delegate returns
    /// the error text for the current value, or null when the value is valid.
    /// </summary>
    /// <param name="showMessage">
    /// Retained for compatibility with earlier callers. The message is always rendered inside
    /// the input; this flag only controls whether the same text is also offered as a tooltip.
    /// </param>
    public static void Attach(ModernInput input, Func<string?> validate, bool showMessage = true)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(validate);
        if (States.TryGetValue(input, out _)) return; // already attached

        var state = new ValidationState(validate);
        States.Add(input, state);

        void Run()
        {
            string? error;
            try { error = validate(); }
            catch { error = S.ValidationUnavailable; }

            input.ErrorText = error ?? string.Empty;
            input.HasError = error is not null;
            input.AccessibleDescription = error ?? string.Empty;
            state.ToolTip.SetToolTip(input, showMessage ? error ?? string.Empty : string.Empty);
        }

        input.GotFocus += (_, _) =>
        {
            state.Touched = true;
            Run();
        };
        input.TextChanged += (_, _) =>
        {
            if (state.Touched) Run();
        };
        input.Leave += (_, _) =>
        {
            state.Touched = true;
            Run();
        };
    }

    /// <summary>Marks a field invalid from a Save handler using the same in-field visuals.</summary>
    public static void SetError(ModernInput input, string? error)
    {
        ArgumentNullException.ThrowIfNull(input);
        input.ErrorText = error ?? string.Empty;
        input.HasError = error is not null;
        input.AccessibleDescription = error ?? string.Empty;
        if (States.TryGetValue(input, out ValidationState? state))
            state.ToolTip.SetToolTip(input, error ?? string.Empty);
    }

    /// <summary>Clears any live error on a field.</summary>
    public static void ClearError(ModernInput input) => SetError(input, null);
}
