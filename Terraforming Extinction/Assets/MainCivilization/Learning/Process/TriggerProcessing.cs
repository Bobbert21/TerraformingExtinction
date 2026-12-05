using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngineInternal;

public readonly struct TriggerData
{
    public readonly RelationshipValues Values;
    public readonly int HabitCounter;
    public readonly bool LivelihoodTriggered;
    public readonly bool DefensiveBelongingTriggered;
    public readonly bool NurtureBelongingTriggered;

    public TriggerData(
        RelationshipValues values,
        int habitCounter,
        bool livelihoodTriggered,
        bool defensiveBelongingTriggered,
        bool nurtureBelongingTriggered)
    {
        Values = values;
        HabitCounter = habitCounter;
        LivelihoodTriggered = livelihoodTriggered;
        DefensiveBelongingTriggered = defensiveBelongingTriggered;
        NurtureBelongingTriggered = nurtureBelongingTriggered;
    }

    public bool AnyTriggered =>
        LivelihoodTriggered || DefensiveBelongingTriggered || NurtureBelongingTriggered;
}


public class TriggerProcessing : MonoBehaviour
{
    private CharacterMainCPort selfMainCPort;
    private LearningProcess learningProcess;
    private void Start()
    {
        selfMainCPort = GetComponent<CharacterMainCPort>();
        learningProcess = GetComponent<LearningProcess>();
    }

    //This compares the expectation and the actual change in stats. Receives from stats from repercussions. If satsifies, then sends to learning process
    //Parameters needed: The RPT env relationship values and the repercussion stats. 
    public void CheckExpectationalTrigger(RelationshipValues envInRPTExpectedModRValues, int habitCounter,
        double lRepercussion, double dbRepercussion, double nbRepercussion)
    {
        //1. Check if the change in stats (with survival + risk adjusted) exceeds character's expectation threshold
        //2. If so trigger the learning process

        //Notes: Have to consider using risk inclinement for negative rewards. Scale by survival by default

        double expectationalThreshold = selfMainCPort.characterPsyche.ExpectationLearningThreshold;

        var stats = selfMainCPort.characterPhysical.Stats;

        double lRepercussionAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(lRepercussion, stats.L, selfMainCPort.characterPsyche.RiskAversion);
        double dbRepercussionAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(dbRepercussion, stats.DB, selfMainCPort.characterPsyche.RiskAversion);
        double nbRepercussionAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(nbRepercussion, stats.NB, selfMainCPort.characterPsyche.RiskAversion);

        double lExpectationAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(envInRPTExpectedModRValues.LivelihoodValue, stats.L, selfMainCPort.characterPsyche.RiskAversion);
        double dbExpectationAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(envInRPTExpectedModRValues.DefensiveBelongingValue, stats.DB, selfMainCPort.characterPsyche.RiskAversion);
        double nbExpectationAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(envInRPTExpectedModRValues.NurtureBelongingValue, stats.NB, selfMainCPort.characterPsyche.RiskAversion);

        double lDiff = Math.Abs(lExpectationAdjusted - lRepercussionAdjusted);
        double dbDiff = Math.Abs(dbExpectationAdjusted - dbRepercussionAdjusted);
        double nbDiff = Math.Abs(nbExpectationAdjusted - nbRepercussionAdjusted);

        TriggerData expectationalTriggerData = new TriggerData(
            //Pass the raw values. Learning will apply the change
            new RelationshipValues((float)lRepercussion, (float)dbRepercussion, (float)nbRepercussion),
            habitCounter,
            livelihoodTriggered: lDiff >= expectationalThreshold,
            defensiveBelongingTriggered: dbDiff >= expectationalThreshold,
            nurtureBelongingTriggered: nbDiff >= expectationalThreshold
        );



        //Trigger learning process (shared with grounded)
        if (expectationalTriggerData.AnyTriggered)
        {
            learningProcess.LearningProcessTrigger(expectationalTriggerData);
        }


    }

    //Check if it activates the grounded trigger. Should be linked to when it experiences the repercussions
    public void CheckGroundedTrigger(int habitCounter,double lRepercussion, double dbRepercussion, double nbRepercussion)
    {
        double lRepercussionAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(lRepercussion, selfMainCPort.characterPhysical.Stats.L, selfMainCPort.characterPsyche.RiskAversion);
        double dbRepercussionAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(dbRepercussion, selfMainCPort.characterPhysical.Stats.DB, selfMainCPort.characterPsyche.RiskAversion);
        double nbRepercussionAdjusted = DMCalculationFunctions.ScaleAndRiskAdjust(nbRepercussion, selfMainCPort.characterPhysical.Stats.NB, selfMainCPort.characterPsyche.RiskAversion);

        double groundedThreshold = selfMainCPort.characterPsyche.GroundedLearningThreshold;

        var triggerData = new TriggerData(
        //Pass the raw values. Learning will apply the change
        new RelationshipValues((float)lRepercussion, (float)dbRepercussion, (float)nbRepercussion),
        habitCounter,
        livelihoodTriggered: lRepercussionAdjusted >= groundedThreshold,
        defensiveBelongingTriggered: dbRepercussionAdjusted >= groundedThreshold,
        nurtureBelongingTriggered: nbRepercussionAdjusted >= groundedThreshold
    );

        if (triggerData.AnyTriggered)
        {
            learningProcess.LearningProcessTrigger(triggerData);
        }
    }

    // Grounded trigger using environmental relationships. Not from repercussions but from checking surroundings (identity detector)
    //Commented out because I don't think you should learn before the repercussions actually happen. Or else what are you actually learning?
    //Also the envCportToSubIdMap does not consider repercussions? It is just using expectations for some reason. It needs to react to something
    /**
    public void CheckGroundedTrigger(
        Dictionary<CharacterMainCPort, SubIdentifierRelationshipNodeInfo> envCPortToSubIdMap)
    {
        double groundedThreshold =
            selfMainCPort.characterPsyche.GroundedLearningThreshold;

        double maxValue = double.MinValue;

        RelationshipValues maxModRValues = new();

        foreach (CharacterMainCPort envMainCPort in envCPortToSubIdMap.Keys)
        {
            RelationshipValues modRValues =
                envCPortToSubIdMap[envMainCPort].RelationshipNode.ModRValues;

            double scaledLChange = DMCalculationFunctions.ScaleSurvivalStatChange(
                modRValues.LivelihoodValue,
                selfMainCPort.characterPhysical.Stats.L
            );

            double scaledDBChange = DMCalculationFunctions.ScaleSurvivalStatChange(
                modRValues.DefensiveBelongingValue,
                selfMainCPort.characterPhysical.Stats.DB
            );

            double scaledNBChange = DMCalculationFunctions.ScaleSurvivalStatChange(
                modRValues.NurtureBelongingValue,
                selfMainCPort.characterPhysical.Stats.NB
            );

            double localMaxChangedValue = Math.Max(
                scaledLChange,
                Math.Max(
                    scaledDBChange,
                    scaledNBChange
                )
            );

            if(localMaxChangedValue > maxValue)
            {
                maxValue = localMaxChangedValue;
                maxModRValues.AddValues(modRValues);
            }
        }

        if (maxValue >= groundedThreshold && maxModRValues != null)
        {
            DecisionMemory decisionMemory = selfMainCPort.characterPsyche.DecisionMemoryBank;
            ScenarioMemory scenarioMemory = selfMainCPort.characterPsyche.ScenarioMemoryBank;
            //Trigger learning process 
            learningProcess.LearningProcessGroundedTrigger(maxModRValues);
        }
    }
    **/
}
