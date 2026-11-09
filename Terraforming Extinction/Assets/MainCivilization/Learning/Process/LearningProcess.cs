using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LearningProcess : MonoBehaviour
{
    // Start is called before the first frame update
    public void LearningProcessGroundedTrigger(RelationshipValues maxModRValues, DecisionMemory decisionMemoryBank, ScenarioMemory scenarioMemoryBank)
    {
        // 1. Check all the events in past, Window of Association. This should include both the Scenario and Decision memory
        // 2. Re-learn these with the new reward
    }

    public void LearningProcessExpectationalTrigger()
    {

    }
}
