using System.Text.Json;
using AlexaSkills.Skills.TimeClock;
using AlexaSkills.Tests.TestSupport;

namespace AlexaSkills.Tests;

/// <summary>
/// Checks Time Clock's task list and dialog against models/timeclock.json. InteractionModelTests checks its intents.
/// </summary>
public class TimeClockModelTests
{
    private static readonly JsonElement InteractionModel = InteractionModels.Load("timeclock");

    private static readonly (string Value, string[] Synonyms)[] TaskValues = InteractionModel.GetProperty("languageModel").GetProperty("types").EnumerateArray()
        .Single(type => type.GetProperty("name").GetString() == "LIST_OF_TASK_NAMES")
        .GetProperty("values").EnumerateArray()
        .Select(value => value.GetProperty("name"))
        .Select(name => (
            name.GetProperty("value").GetString()!.Trim(),
            name.TryGetProperty("synonyms", out var synonyms) ? synonyms.EnumerateArray().Select(synonym => synonym.GetString()!.Trim()).ToArray() : []))
        .ToArray();

    [Fact]
    public void Task_names_match_the_slot_values()
    {
        Assert.Equal(TimeCard.TaskNames.Order(), TaskValues.Select(value => value.Value).Order());
    }

    [Fact]
    public void Each_word_means_one_task()
    {
        // Alexa resolves a synonym to the value it's listed under, so a word under two values would be a coin toss.
        var repeated = TaskValues.SelectMany(value => value.Synonyms.Prepend(value.Value))
            .GroupBy(word => word, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key);

        Assert.Empty(repeated);
    }

    [Fact]
    public void Alexa_can_ask_for_each_slot_the_skill_asks_for()
    {
        // The skill asks for a missing number or task with Dialog.ElicitSlot. Alexa needs the intent in the dialog model,
        // and samples for the slot, to understand a short answer such as "two" or "meetings".
        var dialogIntents = InteractionModel.GetProperty("dialog").GetProperty("intents").EnumerateArray()
            .ToDictionary(intent => intent.GetProperty("name").GetString()!);
        var missing = InteractionModel.GetProperty("languageModel").GetProperty("intents").EnumerateArray()
            .Where(intent => intent.TryGetProperty("slots", out _))
            .SelectMany(intent => intent.GetProperty("slots").EnumerateArray().Select(slot => (Intent: intent.GetProperty("name").GetString()!, Slot: slot)))
            .Where(entry => !entry.Slot.TryGetProperty("samples", out var samples) || samples.GetArrayLength() == 0 || !dialogIntents.ContainsKey(entry.Intent))
            .Select(entry => $"{entry.Intent}.{entry.Slot.GetProperty("name").GetString()}");

        Assert.Empty(missing);
    }

    [Fact]
    public void Alexa_confirms_before_clearing()
    {
        var clear = InteractionModel.GetProperty("dialog").GetProperty("intents").EnumerateArray()
            .Single(intent => intent.GetProperty("name").GetString() == "ClearTimeIntent");
        var promptId = clear.GetProperty("prompts").GetProperty("confirmation").GetString();

        Assert.True(clear.GetProperty("confirmationRequired").GetBoolean());
        Assert.Contains(InteractionModel.GetProperty("prompts").EnumerateArray(), prompt => prompt.GetProperty("id").GetString() == promptId);
    }
}
