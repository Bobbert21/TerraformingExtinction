using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class LearningProcess : MonoBehaviour
{
    // Start is called before the first frame update
    private CharacterPsyche characterPsyche;
    public void LearningProcessGroundedTrigger(RelationshipValues maxModRValues)
    {
        // 1. Check all the events in past, Window of Association. This should include both the Scenario and Decision memory
        // 2. Re-learn these with the new reward

        // 1. Get all memories within the Window of Association
        float currentTime = Time.time;
        float woATimeDuration = (float)characterPsyche.workingMemoryDuration;

        float woACutoffTime = currentTime - woATimeDuration;

        // 2. Filter Decision Memory
        List<DecisionMemoryEntry> woADecisions =
            characterPsyche.DecisionMemoryBank.RecentDecisions
            .Where(entry => entry.LastConsideredTime >= woACutoffTime)
            .ToList();

        // 3. Filter Scenario Memory
        List<ScenarioMemoryEntry> woAScenarios =
            characterPsyche.ScenarioMemoryBank.RecentScenarios
            .Where(entry => entry.LastConsideredTime >= woACutoffTime)
            .ToList();

        foreach (ScenarioMemoryEntry entry in woAScenarios)
        {
            if (entry.Scenario == null)
                continue;

            ApplyRelationshipDelta(entry.Scenario.ModRValues, maxModRValues, (float)characterPsyche.LearningRate);
        }

        foreach (DecisionMemoryEntry entry in woADecisions)
        {
            if (entry.Decision == null)
                continue;

            ApplyRelationshipDelta(entry.Decision.ModRValues, maxModRValues, (float)characterPsyche.LearningRate);
        }

    }

    private void ApplyRelationshipDelta(
    RelationshipValues modRValues,
    RelationshipValues maxModRValues,
    float learningRate)
    {
        if (modRValues == null || maxModRValues == null)
            return;

        if (maxModRValues.LivelihoodValue != 0f)
            modRValues.LivelihoodValue += maxModRValues.LivelihoodValue * learningRate;

        if (maxModRValues.DefensiveBelongingValue != 0f)
            modRValues.DefensiveBelongingValue += maxModRValues.DefensiveBelongingValue * learningRate;

        if (maxModRValues.NurtureBelongingValue != 0f)
            modRValues.NurtureBelongingValue += maxModRValues.NurtureBelongingValue * learningRate;
    }

    public void LearningProcessExpectationalTrigger()
    {

    }
}
