using System.Collections;
using System.Collections.Generic;
using JetBrains.Annotations;
using UnityEngine;



[System.Serializable]
public enum EnumMentalOpportunities
{
    Internal,
    External
}

//Can eliminate ICharacterPsyche. Will only use interface if there will be many subcategories of characters (i.e. enemies, players, allies, etc.)
[CreateAssetMenu(fileName = "CharacterPsycheSO", menuName = "ScriptableObject/CPort/CharacterPsycheSO")]
public class CharacterPsycheSO : ScriptableObject, ICharacterPsyche
{
    [Header("Decision Making Variables")]
    public RelationshipPersonalTreeSO RelationshipPersonalTreeSO;
    public List<CharacterMainCPort> FriendsRanked;
    public List<CharacterMainCPort> EnemiesRanked;
    public Dictionary<CharacterMainCPort, SubIdentifierNode> FriendsCPortToSubNode = new Dictionary<CharacterMainCPort, SubIdentifierNode>();
    public Dictionary<CharacterMainCPort, SubIdentifierNode> EnemiesCPortToSubNode = new Dictionary<CharacterMainCPort, SubIdentifierNode>();
    public EnumPersonalityStats BIdentity;
    //How much to consider stats not the lowest for Action Selection
    public double OpportunismLevel;
    public double PlanningFlexibility;
    public double RiskAversion;
    public double RiskCutoff;
    public double RewardCutoff;
    public double EmpathyLevel;
    public double SelfEfficacy;
    public double ProgressInclination;
    public double InternalMotivationLevel;
    public int MaxHabitCounter = 10;
    public double HabitualTendencies;
    //How many perspectives they can consider
    public int PerspectiveAbility;
    //Consideration of abstract concepts vs. concrete concepts
    public double AbstractInclination;
    //how many actions they can decide
    //Instincts
    public List<InstinctSO> Instincts;

    //Adjust the instinct cutoff
    public double ImpulsiveControlLevel;
    //Adjust the instinct personality trigger value. How likely to do instinct
    public double ImpulsiveInclinationLevel;

    [Header("Learning Variables")]
    //Learning Variables
    public double ExpectationLearningThreshold;
    public double GroundedLearningThreshold;
    //All events in woa that are accounted for in seconds
    public double workingMemoryDuration = 60;
    public int WorkingMemoryCapacity = 3;
    public double LearningRate = 0.1;


    public int CognitiveStamina;
    public DecisionMemory DecisionMemoryBank = new DecisionMemory();
    public ScenarioMemory ScenarioMemoryBank = new ScenarioMemory();
   
    [Header("Identifier Script Variables")]
    public double ProcessingSpeed;
    public float AwarenessLevel;
    public float DistinctiveAbility;
    public float ExistingNodesDistinctiveAbility;
    public float JudgementLevel;
    public float ExtrapolationLevel;
    public float GeneralizationLevel;
}
