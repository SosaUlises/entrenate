using Entrenate.Application.Coach.GlobalCoach.Voice;
using Xunit;

namespace Entrenate.Application.UnitTests.Coach.GlobalCoach.Voice;

public sealed class GlobalCoachSpeechTextNormalizerTests
{
    [Fact]
    public void Normalize_StripsMarkdownWhilePreservingNegationsNumbersAndWarnings()
    {
        var raw = """
            ## Ajuste para hoy
            - **No hagas** sentadilla trasera si te duele la rodilla.
            - Mantené `3 series x 8-10 reps` con **60 kg** y RIR 2 (descanso 90 s).
            - Revisá [tu rutina](/routines) antes de empezar.
            > Advertencia: evitá llegar al fallo en las primeras 2 series.
            """;

        var result = GlobalCoachSpeechTextNormalizer.Normalize(raw, GlobalCoachVoiceOptions.DefaultMaxSpokenChars);

        Assert.False(result.IsEmpty);
        Assert.False(result.ExceedsMaxLength);
        Assert.DoesNotContain("##", result.Text);
        Assert.DoesNotContain("**", result.Text);
        Assert.DoesNotContain("`", result.Text);
        Assert.DoesNotContain("/routines", result.Text);
        Assert.Contains("No hagas sentadilla trasera si te duele la rodilla.", result.Text);
        Assert.Contains("3 series x 8-10 reps con 60 kg y RIR 2 (descanso 90 s).", result.Text);
        Assert.Contains("Revisá tu rutina antes de empezar.", result.Text);
        Assert.Contains("Advertencia: evitá llegar al fallo en las primeras 2 series.", result.Text);
    }

    [Fact]
    public void Normalize_WhenExceedsMaxSpokenChars_FlagsExceedsWithoutTruncating()
    {
        var longText = string.Join(' ', Enumerable.Repeat("Mantené 3 series de 10 reps con RIR 2 y no fuerces el hombro.", 15));
        Assert.True(longText.Length > 600);

        var result = GlobalCoachSpeechTextNormalizer.Normalize(longText, 600);

        Assert.False(result.IsEmpty);
        Assert.True(result.ExceedsMaxLength);
        Assert.Equal(result.Text.Length, result.CharacterCount);
        Assert.True(result.CharacterCount > 600);
        // Must NEVER truncate
        Assert.EndsWith("no fuerces el hombro.", result.Text);
    }

    [Fact]
    public void Normalize_PreservesSportsMathDecimalsRangesNegationsAndFinalWarning()
    {
        var raw = """
            ### Plan sugerido
            - Press inclinado: `3 × 10` con **60–80 kg**, RIR 2–3 y pausa de 1,5 minutos.
            - «No entrenes si aparece dolor» en el hombro izquierdo.
            """;

        var result = GlobalCoachSpeechTextNormalizer.Normalize(raw, 600);

        Assert.False(result.IsEmpty);
        Assert.False(result.ExceedsMaxLength);
        Assert.Contains("3 × 10", result.Text);
        Assert.Contains("60–80 kg", result.Text);
        Assert.Contains("RIR 2–3", result.Text);
        Assert.Contains("1,5 minutos", result.Text);
        Assert.Contains("«No entrenes si aparece dolor»", result.Text);
    }

    [Fact]
    public void Normalize_PreservesFinalWarningOnLongTextAndFlagsExceedsMaxLength()
    {
        var body = string.Join(' ', Enumerable.Repeat("Hacé 3 × 10 con 60–80 kg y RIR 2–3 descansando 1,5 minutos.", 12));
        var raw = body + "\n\n> **Advertencia final:** No entrenes si aparece dolor agudo.";

        var result = GlobalCoachSpeechTextNormalizer.Normalize(raw, 600);

        Assert.True(result.ExceedsMaxLength);
        Assert.Contains("Advertencia final: No entrenes si aparece dolor agudo.", result.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   \r\n  ")]
    [InlineData("---\n***\n``` ```")]
    [InlineData("https://example.com/only-url")]
    public void Normalize_WhenEmptyOrNonSpeakable_ReturnsIsEmpty(string? raw)
    {
        var result = GlobalCoachSpeechTextNormalizer.Normalize(raw, 600);

        Assert.True(result.IsEmpty);
        Assert.False(result.ExceedsMaxLength);
        Assert.Equal(string.Empty, result.Text);
    }
}
