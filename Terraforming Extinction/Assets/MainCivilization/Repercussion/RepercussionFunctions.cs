using System.Collections;
using System.Collections.Generic;
using System.Data;
using UnityEngine;

public static class RepercussionFunctions
{
    //Simplified repercussion. Could remove if i wanted to and just input into the trigger processing directly. This is just a wrapper for the trigger processing. In future need to implement the consequences
    //Includes expectational triggers too. These include the envCPortSubIDMap as the actual repercussion. Then compare to the RPT
    public static void ImplementRepercussion(
        SubIdentifierNode sourceNode,
        EnumActionCharacteristics actionContext,
        TriggerProcessing triggerProcessing,
        RelationshipValues envInRPTExpectedModRValues,
        int habitCounter,
        float lRepercussion = 0,
        float dbRepercussion = 0,
        float nbRepercussion = 0)

        //In future, will incoroporate the repercussion calculations with the equatiosn (I forgot what the equations used in the regex in the Decision Maing functions uses
    {
        //Process the triggers
        triggerProcessing.CheckGroundedTrigger(habitCounter, lRepercussion, dbRepercussion, nbRepercussion);
        triggerProcessing.CheckExpectationalTrigger(envInRPTExpectedModRValues, habitCounter, lRepercussion, dbRepercussion, nbRepercussion);
    }

    //Add Relationship Values from Repercussion
    //Get subidentity, then get the change, and add the relationship change based on LR

    //I DON'T USE THIS ANYMORE. CAN AUTOMATICALLY CALL THE TRIGGER PROCESSING RATHER THAN USE THIS (reason being that this will do what grounded trigger do with the values and secnarios)
    /**
    public static void ImplementRepercussion(
         SubIdentifierNode sourceNode,
         EnumActionCharacteristics actionContext,
         TriggerProcessing triggerProcessing,
         float lValue = 0,
         float dbValue = 0,
         float nbValue = 0,
         //0 - 1
         float learningRate = 0.01f)
    {
        float lDelta = lValue * learningRate;
        float dbDelta = dbValue * learningRate;
        float nbDelta = nbValue * learningRate;
        Debug.Log("Changes in relationship: L value " + lDelta + " DB Value " + dbDelta + " NB Value " + nbDelta);
        List<NeScenarioNode> relationships = sourceNode.RelationshipNodes;

        NeScenarioNode mainNode = null;
        NeScenarioNode actionNode = null;

        // Single pass: identify nodes that are main nodes (no actions) or the action node of interest
        foreach (NeScenarioNode node in relationships)
        {
            if (node.ActionContext == EnumActionCharacteristics.Main)
                mainNode = node;
            //The else here prevents the actionNode to also be the main node (which would duplicate the values)
            else if (node.ActionContext == actionContext)
                actionNode = node;
        }

        //Update or create node with the actioncontext
        if (actionNode != null)
        {
            //action node found
            Debug.Log("Action node found " + actionNode.Name);
            actionNode.ModRValues.LivelihoodValue += lDelta;
            actionNode.ModRValues.DefensiveBelongingValue += dbDelta;
            actionNode.ModRValues.NurtureBelongingValue += nbDelta;
        }
        //Make sure that if no nodes are found, doesn't create new node same as main node
        else if(actionContext != EnumActionCharacteristics.Main) 
        {
            Debug.Log("No action node found and creating new one");
            relationships.Add(new NeScenarioNode(
                actionContext.ToString(), new RelationshipValues(0,0,0),
                new RelationshipValues(lDelta, dbDelta, nbDelta),
                actionContext, null, null, 0, sourceNode));
        }

        //Update or create Main (None) node
        if (mainNode != null)
        {
            Debug.Log("Main node found with name " + mainNode.Name);
            mainNode.ModRValues.LivelihoodValue += lDelta;
            mainNode.ModRValues.DefensiveBelongingValue += dbDelta;
            mainNode.ModRValues.NurtureBelongingValue += nbDelta;
        }
        else
        {
            Debug.Log("No main node found and creating new one");
            relationships.Add(
                new NeScenarioNode(
                    "Main Node",
                    //PRValues
                    new RelationshipValues(0,0,0),
                    //ModRValues
                    new RelationshipValues(lDelta, dbDelta, nbDelta),
                    EnumActionCharacteristics.Main, 
                    null,
                    null,
                    0,
                    sourceNode
                    )
                );
        }

        //Process the triggers
        triggerProcessing.CheckGroundedTrigger(lValue, dbValue, nbValue);

    }

}
    **/
}