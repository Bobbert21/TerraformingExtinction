using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CharacterMainCPort : MonoBehaviour
{
    
    public CharacterMainCPortSO characterMainCPortSO;

    //Do not edit
    //To-Do: Make these privates
    public string Name;
    public CharacterPsyche characterPsyche;
    public CharacterPhysical characterPhysical;

    [Header("Learning and Memory")]
    public LearningProcess learningProcess;
    public TriggerProcessing triggerProcessing;

    private void Start()
    { 
        Name = characterMainCPortSO.Name;
        characterPsyche = new CharacterPsyche(characterMainCPortSO.CharacterPsycheSO);
        characterPhysical = new CharacterPhysical(characterMainCPortSO.CharacterPhysicalSO);
        triggerProcessing = triggerProcessing ?? new TriggerProcessing();
        learningProcess = learningProcess ?? new LearningProcess();
    }

    public void Initialize()
    {
        if(characterMainCPortSO == null)
        {
            Debug.LogError("CharacterMainCPortSO is not assigned!");
            return;
        }

        if(Name == null || Name == "")
        {
            Name = characterMainCPortSO.Name;
            characterPsyche = new CharacterPsyche(characterMainCPortSO.CharacterPsycheSO);
            characterPhysical = new CharacterPhysical(characterMainCPortSO.CharacterPhysicalSO);
        }
    }
}
