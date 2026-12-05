using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class LearningProcess : MonoBehaviour
{
    // Start is called before the first frame update
    private CharacterPsyche characterPsyche;
    private CharacterMainCPort selfMainCPort;

    private void Start()
    {
        selfMainCPort = GetComponent<CharacterMainCPort>();
        characterPsyche = selfMainCPort.characterPsyche;
    }
    public void LearningProcessTrigger(TriggerData trigger)
    {
        float currentTime = Time.time;
        float woATimeDuration = (float)characterPsyche.workingMemoryDuration;
        float woACutoffTime = currentTime - woATimeDuration;
        float learningRate = (float)characterPsyche.LearningRate;

        List<DecisionMemoryEntry> woADecisions =
            characterPsyche.DecisionMemoryBank.RecentDecisions
            .Where(entry => entry.LastConsideredTime >= woACutoffTime)
            .ToList();

        List<ScenarioMemoryEntry> woAScenarios =
            characterPsyche.ScenarioMemoryBank.RecentScenarios
            .Where(entry => entry.LastConsideredTime >= woACutoffTime)
            .ToList();

        foreach (ScenarioMemoryEntry entry in woAScenarios)
        {
            if (entry.Scenario == null)
                continue;

            ApplyRelationshipDelta(entry.Scenario.ModRValues, trigger, learningRate);
        }

        foreach (DecisionMemoryEntry entry in woADecisions)
        {
            if (entry.Decision == null)
                continue;

            ApplyRelationshipDelta(entry.Decision.ModRValues, trigger, learningRate);
        }
    }

    // LearningProcess: no scaling here, and write back to the object
    private void ApplyRelationshipDelta(
        RelationshipValues current,
        TriggerData trigger,
        float learningRate)
    {
        if (current == null || trigger.Values == null)
            return;

        float adjustedLearningRate = DMCalculationFunctions.LearningRateAdjustment(learningRate, trigger.HabitCounter);

        if (trigger.LivelihoodTriggered)
        {
            double currentLAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(current.LivelihoodValue, selfMainCPort.characterPhysical.Stats.L, selfMainCPort.characterPsyche.RiskAversion);
            double triggerLAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(trigger.Values.LivelihoodValue, selfMainCPort.characterPhysical.Stats.L, selfMainCPort.characterPsyche.RiskAversion);
            current.LivelihoodValue +=
                ((float)triggerLAdjusted - (float)currentLAdjusted) * adjustedLearningRate;
        }
            

        if (trigger.DefensiveBelongingTriggered)
        {
            double currentDBAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(current.DefensiveBelongingValue, selfMainCPort.characterPhysical.Stats.DB, selfMainCPort.characterPsyche.RiskAversion);
            double triggerDBAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(trigger.Values.DefensiveBelongingValue, selfMainCPort.characterPhysical.Stats.DB, selfMainCPort.characterPsyche.RiskAversion);
            current.DefensiveBelongingValue +=
                ((float)triggerDBAdjusted - (float)currentDBAdjusted) * adjustedLearningRate;
        }


        if (trigger.NurtureBelongingTriggered)
        {
            double currentNBAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(current.NurtureBelongingValue, selfMainCPort.characterPhysical.Stats.NB, characterPsyche.RiskAversion);
            double triggerNBAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(trigger.Values.NurtureBelongingValue, selfMainCPort.characterPhysical.Stats.NB, characterPsyche.RiskAversion);
            current.NurtureBelongingValue +=
                ((float)triggerNBAdjusted - (float)currentNBAdjusted) * adjustedLearningRate;
        }
           
    }

    
}
