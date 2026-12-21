using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Lumina.Text.Expressions;
using Lumina.Text.Payloads;
using Lumina.Text.ReadOnly;

namespace EchoData.Dialogue;

/// <summary>Female and male plain text of a sheet text, or why it cannot be evaluated offline.</summary>
/// <param name="Female">The collapsed text for a female character, without a speaker prefix; null when <paramref name="UnsupportedReason"/> is set.</param>
/// <param name="Male">The collapsed text for a male character, without a speaker prefix; null when <paramref name="UnsupportedReason"/> is set.</param>
/// <param name="UnsupportedReason">The macro code name that stopped evaluation, or null.</param>
/// <param name="FemaleSpeaker">The collapsed speaker prefix for a female character; null without a prefix or when it is empty.</param>
/// <param name="MaleSpeaker">The collapsed speaker prefix for a male character; null without a prefix or when it is empty.</param>
/// <param name="PrefixUnclosed">True when the text opens a speaker prefix that no top-level text payload closes.</param>
/// <param name="PrefixUnsupportedReason">The macro code name that stopped the evaluation of the speaker prefix alone, or null.</param>
internal readonly record struct SheetTextForms(
    string? Female,
    string? Male,
    string? UnsupportedReason,
    string? FemaleSpeaker = null,
    string? MaleSpeaker = null,
    bool PrefixUnclosed = false,
    string? PrefixUnsupportedReason = null);

/// <summary>
/// Renders sheet text the way the Talk addon text reaches the consumer (legacy <c>SeString.TextValue</c>),
/// with the player name as <see cref="DialogueText.PlayerPlaceholder"/> and gender conditions resolved.
/// </summary>
/// <remarks>
/// Speaker prefix: when the first top-level payload is a text payload that starts with <c>(-</c> after
/// leading whitespace, the prefix runs up to the first <c>-)</c> in that or a later top-level text payload.
/// The game shows the prefix as the speaker, not in the text, so prefix and rest are rendered apart per
/// gender: the speaker is the collapsed prefix (null when empty), the text the collapsed rest. An
/// unsupported macro in the rest makes the row unsupported; one only in the prefix sets
/// <see cref="SheetTextForms.PrefixUnsupportedReason"/> and leaves both speakers null. Without any closing
/// <c>-)</c> nothing is split and <see cref="SheetTextForms.PrefixUnclosed"/> is set. A prefix produced
/// by a macro (e.g. inside an <c>If</c> branch) is not detected.
/// </remarks>
internal static class SheetTextEvaluator
{
    private const uint GenderGlobalNumber = 4;
    private const uint PlayerNameGlobalString = 1;

    private const string PrefixOpen = "(-";
    private const string PrefixClose = "-)";

    internal static SheetTextForms Evaluate(ReadOnlySeString text)
    {
        var payloads = new List<ReadOnlySePayload>();
        foreach (var payload in text)
            payloads.Add(payload);

        if (FindPrefix(payloads) is not { } prefix)
            return EvaluateWhole(payloads, prefixUnclosed: false);
        if (prefix.CloseIndex < 0)
            return EvaluateWhole(payloads, prefixUnclosed: true);

        var female = new StringBuilder();
        var male = new StringBuilder();
        var reason = RenderRest(payloads, prefix, female: true, female) ?? RenderRest(payloads, prefix, female: false, male);
        if (reason is not null)
            return new SheetTextForms(null, null, reason);

        var femaleSpeaker = new StringBuilder();
        var maleSpeaker = new StringBuilder();
        var prefixReason = RenderPrefix(payloads, prefix, female: true, femaleSpeaker)
                           ?? RenderPrefix(payloads, prefix, female: false, maleSpeaker);
        return new SheetTextForms(
            DialogueText.Collapse(female.ToString()),
            DialogueText.Collapse(male.ToString()),
            null,
            prefixReason is null ? Speaker(femaleSpeaker) : null,
            prefixReason is null ? Speaker(maleSpeaker) : null,
            PrefixUnsupportedReason: prefixReason);
    }

    private static SheetTextForms EvaluateWhole(List<ReadOnlySePayload> payloads, bool prefixUnclosed)
    {
        var female = new StringBuilder();
        var male = new StringBuilder();
        var reason = RenderPayloads(payloads, 0, payloads.Count, female: true, female)
                     ?? RenderPayloads(payloads, 0, payloads.Count, female: false, male);
        if (reason is not null)
            return new SheetTextForms(null, null, reason, PrefixUnclosed: prefixUnclosed);

        return new SheetTextForms(
            DialogueText.Collapse(female.ToString()), DialogueText.Collapse(male.ToString()), null, PrefixUnclosed: prefixUnclosed);
    }

    /// <summary>Where the speaker prefix starts and ends.</summary>
    /// <param name="FirstText">Text of the first payload.</param>
    /// <param name="Start">Index in <paramref name="FirstText"/> right after <c>(-</c>.</param>
    /// <param name="CloseIndex">Payload holding the closing <c>-)</c>, -1 when there is none.</param>
    /// <param name="CloseText">Text of that payload.</param>
    /// <param name="CloseAt">Index of <c>-)</c> in <paramref name="CloseText"/>.</param>
    private readonly record struct PrefixBounds(string FirstText, int Start, int CloseIndex, string CloseText, int CloseAt);

    private static PrefixBounds? FindPrefix(List<ReadOnlySePayload> payloads)
    {
        if (payloads.Count == 0 || payloads[0].Type != ReadOnlySePayloadType.Text)
            return null;

        var first = TextOf(payloads[0]);
        var open = 0;
        while (open < first.Length && char.IsWhiteSpace(first[open]))
            open++;
        if (string.CompareOrdinal(first, open, PrefixOpen, 0, PrefixOpen.Length) != 0)
            return null;

        var start = open + PrefixOpen.Length;
        var closeAt = first.IndexOf(PrefixClose, start, StringComparison.Ordinal);
        if (closeAt >= 0)
            return new PrefixBounds(first, start, 0, first, closeAt);

        for (var i = 1; i < payloads.Count; i++)
        {
            if (payloads[i].Type != ReadOnlySePayloadType.Text)
                continue;
            var text = TextOf(payloads[i]);
            closeAt = text.IndexOf(PrefixClose, StringComparison.Ordinal);
            if (closeAt >= 0)
                return new PrefixBounds(first, start, i, text, closeAt);
        }

        return new PrefixBounds(first, start, -1, "", -1);
    }

    private static string? RenderPrefix(List<ReadOnlySePayload> payloads, PrefixBounds prefix, bool female, StringBuilder output)
    {
        if (prefix.CloseIndex == 0)
        {
            output.Append(prefix.FirstText, prefix.Start, prefix.CloseAt - prefix.Start);
            return null;
        }

        output.Append(prefix.FirstText, prefix.Start, prefix.FirstText.Length - prefix.Start);
        var reason = RenderPayloads(payloads, 1, prefix.CloseIndex, female, output);
        output.Append(prefix.CloseText, 0, prefix.CloseAt);
        return reason;
    }

    private static string? RenderRest(List<ReadOnlySePayload> payloads, PrefixBounds prefix, bool female, StringBuilder output)
    {
        var restStart = prefix.CloseAt + PrefixClose.Length;
        output.Append(prefix.CloseText, restStart, prefix.CloseText.Length - restStart);
        return RenderPayloads(payloads, prefix.CloseIndex + 1, payloads.Count, female, output);
    }

    private static string? Speaker(StringBuilder prefix)
    {
        var speaker = DialogueText.Collapse(prefix.ToString());
        return speaker.Length == 0 ? null : speaker;
    }

    private static string? RenderPayloads(List<ReadOnlySePayload> payloads, int from, int to, bool female, StringBuilder output)
    {
        for (var i = from; i < to; i++)
        {
            var reason = RenderPayload(payloads[i], female, output);
            if (reason is not null)
                return reason;
        }
        return null;
    }

    private static string? Render(ReadOnlySeString text, bool female, StringBuilder output)
    {
        foreach (var payload in text)
        {
            var reason = RenderPayload(payload, female, output);
            if (reason is not null)
                return reason;
        }
        return null;
    }

    private static string? RenderPayload(ReadOnlySePayload payload, bool female, StringBuilder output) =>
        payload.Type == ReadOnlySePayloadType.Text
            ? AppendText(payload, output)
            : RenderMacro(payload, female, output);

    private static string TextOf(ReadOnlySePayload payload) => Encoding.UTF8.GetString(payload.Body.Span);

    private static string? AppendText(ReadOnlySePayload payload, StringBuilder output)
    {
        output.Append(TextOf(payload));
        return null;
    }

    private static string? RenderMacro(ReadOnlySePayload payload, bool female, StringBuilder output)
    {
        var code = payload.MacroCode;
        switch (code)
        {
            case MacroCode.NewLine:
                output.Append('\n');
                return null;
            case MacroCode.NonBreakingSpace or MacroCode.Hyphen or MacroCode.SoftHyphen:
            case MacroCode.Color or MacroCode.EdgeColor or MacroCode.ShadowColor or MacroCode.ColorType
                or MacroCode.EdgeColorType or MacroCode.Bold or MacroCode.Italic or MacroCode.Edge
                or MacroCode.Shadow or MacroCode.Icon or MacroCode.Icon2 or MacroCode.Scale or MacroCode.Sound
                or MacroCode.SetResetTime or MacroCode.SetTime or MacroCode.Wait or MacroCode.Key:
                return null;
            case MacroCode.PcName:
                output.Append(DialogueText.PlayerPlaceholder);
                return null;
            case MacroCode.String:
                return AppendPlayerName(IsPlayerNameString(payload), code, output);
            case MacroCode.Split:
                return AppendPlayerName(IsSplitPlayerName(payload), code, output);
            case MacroCode.Ruby:
                return RenderBranch(Expression(payload, 0), female, code, output);
            case MacroCode.If:
                return RenderIf(payload, female, output);
            case MacroCode.IfPcGender:
                return RenderBranch(Expression(payload, female ? 2 : 1), female, code, output);
            default:
                return code.ToString();
        }
    }

    private static string? AppendPlayerName(bool isPlayerName, MacroCode code, StringBuilder output)
    {
        if (!isPlayerName)
            return code.ToString();
        output.Append(DialogueText.PlayerPlaceholder);
        return null;
    }

    private static string? RenderIf(ReadOnlySePayload payload, bool female, StringBuilder output)
    {
        var condition = GenderCondition(Expression(payload, 0));
        if (condition is null)
            return nameof(MacroCode.If);
        var takeThen = condition.Value == female;
        return RenderBranch(Expression(payload, takeThen ? 1 : 2), female, MacroCode.If, output);
    }

    /// <returns>True when the condition holds for a female character, false when it holds for a male one, null when it is no gender test.</returns>
    private static bool? GenderCondition(ReadOnlySeExpression? condition)
    {
        if (condition is not { } expression)
            return null;
        if (IsGlobalNumber(expression, GenderGlobalNumber))
            return true;
        if (!expression.TryGetBinaryExpression(out var type, out var left, out var right)
            || !IsGlobalNumber(left, GenderGlobalNumber)
            || !right.TryGetInt(out var value) || value != 0)
            return null;
        return type switch
        {
            (byte)ExpressionType.Equal => false,
            (byte)ExpressionType.NotEqual => true,
            _ => null,
        };
    }

    private static string? RenderBranch(ReadOnlySeExpression? branch, bool female, MacroCode code, StringBuilder output)
    {
        if (branch is not { } expression)
            return null;
        if (expression.TryGetString(out var text))
            return Render(text, female, output);
        if (expression.TryGetInt(out var number))
        {
            output.Append(number.ToString(CultureInfo.InvariantCulture));
            return null;
        }
        return code.ToString();
    }

    private static bool IsPlayerNameString(ReadOnlySePayload payload) =>
        Expression(payload, 0) is { } expression && IsParameter(expression, ExpressionType.GlobalString, PlayerNameGlobalString);

    private static bool IsSplitPlayerName(ReadOnlySePayload payload)
    {
        if (Expression(payload, 0) is not { } source || !source.TryGetString(out var text))
            return false;
        foreach (var inner in text)
        {
            if (inner.Type == ReadOnlySePayloadType.Macro && inner.MacroCode == MacroCode.String && IsPlayerNameString(inner))
                return true;
        }
        return false;
    }

    private static bool IsGlobalNumber(ReadOnlySeExpression expression, uint index) =>
        IsParameter(expression, ExpressionType.GlobalNumber, index);

    private static bool IsParameter(ReadOnlySeExpression expression, ExpressionType parameterType, uint index) =>
        expression.TryGetParameterExpression(out var type, out var operand)
        && type == (byte)parameterType
        && operand.TryGetUInt(out var value)
        && value == index;

    private static ReadOnlySeExpression? Expression(ReadOnlySePayload payload, int position)
    {
        var current = 0;
        foreach (var expression in payload)
        {
            if (current++ == position)
                return expression;
        }
        return null;
    }
}
