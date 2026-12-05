using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.TextCore.Text;
using System.Globalization;

//Utility functions for DM Functions
public static class DMCalculationFunctions
{
    //Need to be able to get Enemy entity index eventually
    private static readonly Regex ComplexTermRegex = new(
       @"(?<entity>F\((?<entity_index>-?\d+)\)|A|N)-(?<relation>ModR|PR|SR):(?<stat>L|DB|NB|B)\((?<target>E\((?<target_index>-?\d+)\)|N|A|-(?<specific>\w+)-)\)",
       RegexOptions.Compiled);
    //A-ModR:DB(N)

    private static readonly Regex SimpleTermRegex = new(
    @"(?<stat>L|DB|NB)\((?<target>A|N|F\((?<fIndex>-?\d+)\)|E\((?<eIndex>-?\d+)\))\)",
    RegexOptions.Compiled);

    private static readonly Regex EmpTermRegex = new(
        @"Emp\((?<origin>A|N)\-(?<end>A|N)\)",
        RegexOptions.Compiled);

    // Accepts negatives, decimals, exponents, and values wrapped in parentheses by Num()
    private const string NumPattern = @"\(?-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?\)?";
    private static readonly Regex ScaleChgRegex = new(
        @"ScaleChg\(\s*(?<initial_value>" + NumPattern + @")\s*,\s*(?<change_value>" + NumPattern + @")\s*\)",
        RegexOptions.Compiled);

    // Culture-safe, parenthesised so "10 - -5" and "2 * -3" evaluate correctly
    private static string Num(double v) =>
        "(" + v.ToString("R", CultureInfo.InvariantCulture) + ")";

    private static double ParseNum(string s) =>
        double.Parse(s.Trim('(', ')'), NumberStyles.Float, CultureInfo.InvariantCulture);
    // Function to parse dynamic terms like N-ModR:L(E(1))
    //Could add F- or friend into this later on. Friend as target too


    public static double ParseComplexTerm(Match match, CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode)
    {
        if (!match.Success) throw new ArgumentException("Invalid match passed to ParseComplexTerm");
        //1. Find Entity
        //2. Find Target
        //3. Find Target in Relationship (from Entity)
        //4. Find average if needed
        string entity = match.Groups["entity"].Value;
        string relationType = match.Groups["relation"].Value;
        string stat = match.Groups["stat"].Value;
        string target = match.Groups["target"].Value;

        if (relationType != "ModR")
            throw new ArgumentException($"Relationship type not implemented yet: {relationType}");

        // 1. Entities (whose view of the relationship we want)
        var entities = new List<CharacterMainCPort>();
        //enemy. Default is agent's enemies. If want to do env enemies, could do N-env 
        if (entity == "A") entities.Add(agent);
        else if (entity == "N") entities.Add(env);
        else
        {
            int idx = int.Parse(match.Groups["entity_index"].Value);
            var friends = agent.characterPsyche.FriendsRanked;
            if (idx == -1) entities.AddRange(friends);
            else if (idx >= 0 && idx < friends.Count) entities.Add(friends[idx]);
        }

        if (entities.Count == 0)
        {
            Debug.Log($"No entity found for '{match.Value}'. Returning 0.");
            return 0;
        }

        // 2. Average the stat over every (entity -> target) relationship node found
        //2. Obtain Target
        //Agent or env need to be found through tree  and enemies and friends need to be found through the list of enemies and friends
        //Agent or Env: Character Main CPort to include the character physical and psyche to find in the relationship trees
        //Enemies
        double total = 0;
        int count = 0;
        foreach (CharacterMainCPort entityChar in entities)
        {
            foreach (NeScenarioNode node in GetTargetRelationshipNodes(match, target, entityChar, agent, env, envInAgentRPTNode))
            {
                if (node == null) continue;
                RelationshipValues v = node.ModRValues;
                total += stat switch
                {
                    "L" => v.LivelihoodValue,
                    "DB" => v.DefensiveBelongingValue,
                    "NB" => v.NurtureBelongingValue,
                    "B" => (v.DefensiveBelongingValue + v.NurtureBelongingValue) / 2,
                    _ => throw new ArgumentException($"Unknown stat: {stat}")
                };
                count++;
            }
        }

        if (count == 0)
        {
            Debug.Log($"No relationship nodes found for '{match.Value}'. Returning 0.");
            return 0;
        }
        return total / count;
    }

    private static IEnumerable<NeScenarioNode> GetTargetRelationshipNodes(
        Match match, string target, CharacterMainCPort entityChar,
        CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode)
    { 
        //If entity is agent and target is env, then will use parameter
        //If entity is agent and target is not env, then will have to find it either in enemy or friend
        //If entity is not agent, then will have to find identity in the entity's RPT. If doesn't exist, then cannot calculate
        if (target == "A") { yield return GetRelationshipNode(entityChar, agent, agent, env, envInAgentRPTNode); yield break; }
        if (target == "N") { yield return GetRelationshipNode(entityChar, env, agent, env, envInAgentRPTNode); yield break; }

        if (target.StartsWith("E("))
        {
            // The entity's own enemy list
            int idx = int.Parse(match.Groups["target_index"].Value);
            //this is when E(-1). So want to see all of the average of the enemy
            //in future if needed not average but culmulative sum, then can use E(-2)
            if (idx == -1)
            {
                foreach (SubIdentifierNode enemyNode in entityChar.characterPsyche.EnemiesCPortToSubNode.Values)
                    yield return enemyNode.GetMainRelationshipNode();
            }
            else
            {
                SubIdentifierNode enemyNode = GetEnemyByIndex(entityChar, idx);
                if (enemyNode != null) yield return enemyNode.GetMainRelationshipNode();
            }
            yield break;
        }

        if (target.StartsWith("-"))
        {
            string specific = match.Groups["specific"].Value;
            CharacterMainCPort named = GlobalCharacterDictionary.AllCharacters.FirstOrDefault(c => c.Name == specific);
            if (named != null) yield return GetRelationshipNode(entityChar, named, agent, env, envInAgentRPTNode);
        }
    }

    // Relationship node of `to` as seen from `from`'s relationship tree
    private static NeScenarioNode GetRelationshipNode(
        CharacterMainCPort from, CharacterMainCPort to,
        CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode)
    {
        if (from == agent && to == env) return envInAgentRPTNode;

        if (from == to)
            return from.characterPsyche.GetSelfSubIdentifier().ScenarioRelationshipNode;

        SubIdentifierNode fromSelf = from.characterPsyche.GetSelfSubIdentifier();
        SubIdentifierNode found = AdaptiveIdentifierFunctions.FindSubidentifierNodeWithAppearanceAndAction(
            from.characterPsyche.RelationshipPersonalTree,
            fromSelf.Parent.Identifier,
            to.characterPhysical.appearanceCharacteristics,
            to.characterPhysical.actionCharacteristics);

        if (found == null)
            Debug.LogWarning($"{from.Name} has no relationship node for {to.Name}.");
        return found?.ScenarioRelationshipNode;
    }



    // 0-based now, to match F(n) and ParseSimpleTerm
    public static SubIdentifierNode GetEnemyByIndex(CharacterMainCPort agent, int index)
    {
        var ranked = agent.characterPsyche.EnemiesRanked;
        if (index < 0 || index >= ranked.Count) return null;
        return agent.characterPsyche.EnemiesCPortToSubNode[ranked[index]];
    }


    public static double ParseScaleChangeTerm(Match match)
    {
        if (!match.Success) throw new ArgumentException("Invalid match passed to ParseScaleChange");
        double initialValue = ParseNum(match.Groups["initial_value"].Value);
        double changeValue = ParseNum(match.Groups["change_value"].Value);
        return ScaleSurvivalStatChange(changeValue, initialValue);
    }

    public static double ParseSimpleTerm(Match match, CharacterMainCPort agent, CharacterMainCPort env)
    {
        // Simple terms such as L(E), DB(N), etc.
        if (!match.Success)
        {
            throw new ArgumentException("Invalid match passed to ParseSimpleTerm");
        }


        // Extract the stat and target from the matched term
        string stat = match.Groups["stat"].Value;
        string target = match.Groups["target"].Value;

        // Select the correct stat based on the target
        if (target == "A")
        {
            // Return the value from the agent's stats based on the stat
            return stat switch
            {
                "L" => agent.characterPhysical.Stats.L,
                "DB" => agent.characterPhysical.Stats.DB,
                "NB" => agent.characterPhysical.Stats.NB,
                _ => throw new ArgumentException($"Unknown stat: {stat}")
            };
        }
        else if (target == "N")
        {
            // Return the value from the env's stats based on the stat
            return stat switch
            {
                "L" => env.characterPhysical.Stats.L,
                "DB" => env.characterPhysical.Stats.DB,
                "NB" => env.characterPhysical.Stats.NB,
                _ => throw new ArgumentException($"Unknown stat: {stat}")
            };
        }
        else if (target.StartsWith("E(") || target.StartsWith("F("))
        {
            // Handle case when target is "E" or "F"
            int index = -2;

            List<CharacterMainCPort> targetEOrF = new List<CharacterMainCPort>();
            if (target.StartsWith("E("))
            {
                targetEOrF = agent.characterPsyche.EnemiesRanked;
                index = int.Parse(match.Groups["eIndex"].Value);
            }
            else if (target.StartsWith("F("))
            {
                targetEOrF = agent.characterPsyche.FriendsRanked;
                index = int.Parse(match.Groups["fIndex"].Value);
            }

            if (index == -1)
            {
                // Collect the stats from all enemies in the EnemyTest list
                List<double> targetStats = new List<double>();

                foreach (var eOrFCPort in targetEOrF)
                {

                    double targetStat = stat switch
                    {
                        "L" => eOrFCPort.characterPhysical.Stats.L,
                        "DB" => eOrFCPort.characterPhysical.Stats.DB,
                        "NB" => eOrFCPort.characterPhysical.Stats.NB,
                        _ => throw new ArgumentException($"Unknown stat: {stat}")
                    };

                    // Add the stat value to the list
                    targetStats.Add(targetStat);
                }

                // Calculate the average of the collected stats
                if (targetStats.Count > 0)
                {
                    return targetStats.Average();
                }
                else
                {
                    throw new ArgumentException("No friends or enemies found in character.");
                }
            }
            else
            {
                // If index is not -1, handle the individual enemy
                var eOrFCPort = targetEOrF.ElementAtOrDefault(index);
                if (eOrFCPort != null)
                {

                    return stat switch
                    {
                        "L" => eOrFCPort.characterPhysical.Stats.L,
                        "DB" => eOrFCPort.characterPhysical.Stats.DB,
                        "NB" => eOrFCPort.characterPhysical.Stats.NB,
                        _ => throw new ArgumentException($"Unknown stat: {stat}")
                    };
                }
                else
                {
                    throw new ArgumentException($"Invalid enemy or friend index: {index}");
                }
            }
        }
        else
        {
            // Handle unmatched targets
            throw new ArgumentException($"Unsupported target: {target}");
        }


        // Handle unmatched terms
        throw new ArgumentException($"Unable to parse simple term: {match}");
    }

    public static double ParseEmpTerm(Match match, CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTRelationshipNode)
    {
        // Match the pattern "Emp(A-N)" or "Emp(N-A)"
        //NOTE: Could get rid of Emp(N-A). When is this ever going to be used??
        if (!match.Success)
        {
            throw new ArgumentException("Invalid match passed to ParseEmpTerm");
        }


        string origin = match.Groups["origin"].Value;
        string end = match.Groups["end"].Value;

        // Determine origin empathy level and character
        double originEmpathyLevel = 0;
        CharacterPsyche originCharacter = null;
        CharacterPsyche endCharacter = null;

        if (origin == "N")
        {
            originEmpathyLevel = env.characterPsyche.EmpathyLevel;
            originCharacter = env.characterPsyche;
        }
        else if (origin == "A")
        {
            originEmpathyLevel = agent.characterPsyche.EmpathyLevel;
            originCharacter = agent.characterPsyche;
        }

        // Determine end character that empathy is towards
        //NOTE: Will not use for now since I don't see how Emp(N-A) will be used so assume it is always Emp(A-N). If so, can simplify the regex just to detect Emp not Emp(N-A) or Emp(A-N)
        if (end == "A")
            endCharacter = agent.characterPsyche;
        else if (end == "N")
            endCharacter = env.characterPsyche;

        // Calculate the PR scale
        //TO-DO: Change PR to MODR since thinking about getting rid of PR
        RelationshipValues envInAgentRelationshipValues = envInAgentRPTRelationshipNode.ModRValues;
        double modRScale = envInAgentRelationshipValues.NurtureBelongingValue + envInAgentRelationshipValues.DefensiveBelongingValue;
        modRScale /= 100;

        return CalculateFormulaAdjustedEmpathyPRStat(originEmpathyLevel, modRScale);

        // Handle unmatched terms
        throw new ArgumentException($"Unable to parse special term: {match}");
    }

    public static double CalculateFormulaAdjustedEmpathyPRStat(double empathyLevel, double individualPRScale)
    {
        return empathyLevel / 10 + individualPRScale * 2 / 3;
    }

    //get all the mod values for calculating formula/predictor adjusted with relationship value
    //Will use the relationship node of the env from the character's view
    public static (double l, double db, double nb) ReturnModValuesWithCharacter(NeScenarioNode envInCharacterRelationshipNode, double relationshipValueWithCharacter = 1)
    {
        RelationshipValues modRRelationshipValues = envInCharacterRelationshipNode.ModRValues;
        double l = modRRelationshipValues.LivelihoodValue * relationshipValueWithCharacter;
        double db = modRRelationshipValues.DefensiveBelongingValue * relationshipValueWithCharacter;
        double nb = modRRelationshipValues.NurtureBelongingValue * relationshipValueWithCharacter;

        return (l: l, db: db, nb: nb);
    }


    public static string EvaluateCustomFunctionsUntilDone(string formula)
    {
        formula = EvaluateCustomFunctions(formula);
        return EvaluateBasicExpression(formula).ToString("R", CultureInfo.InvariantCulture);
    }

    public static string EvaluateCustomFunctions(string formula)
    {
        while (formula.Contains("Mathf.Max") || formula.Contains("Mathf.Min"))
        {
            // The last-starting function can't contain another one, so it is always innermost
            int maxIdx = formula.LastIndexOf("Mathf.Max");
            int minIdx = formula.LastIndexOf("Mathf.Min");
            bool isMax = maxIdx > minIdx;
            int startIndex = isMax ? maxIdx : minIdx;

            int openParen = formula.IndexOf('(', startIndex);
            int closeParen = FindMatchingParenthesis(formula, openParen);
            string[] splitArgs = SplitArguments(formula.Substring(openParen + 1, closeParen - openParen - 1));

            if (splitArgs.Length != 2)
                throw new ArgumentException($"{(isMax ? "Mathf.Max" : "Mathf.Min")} expects 2 arguments but got {splitArgs.Length} in: {formula}");

            double a = EvaluateBasicExpression(splitArgs[0]);
            double b = EvaluateBasicExpression(splitArgs[1]);
            double result = isMax ? Math.Max(a, b) : Math.Min(a, b);

            formula = formula.Substring(0, startIndex) + Num(result) + formula.Substring(closeParen + 1);
        }
        return formula;
    }

    // Now throws instead of silently returning 0, so a typo in a formula string is visible
    public static double EvaluateBasicExpression(string expression)
    {
        try
        {
            using var table = new DataTable();
            return Convert.ToDouble(table.Compute(expression, string.Empty), CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Could not evaluate expression '{expression}': {ex.Message}", ex);
        }
    }

    private static string TranslateEnumToString(EnumPersonalityStats stat)
    {
        if (stat == EnumPersonalityStats.L)
        {
            return "L(A)";
        }
        else if (stat == EnumPersonalityStats.NB)
        {
            return "NB(A)";
        }
        else if (stat == EnumPersonalityStats.DB)
        {
            return "DB(A)";
        }
        else if (stat == EnumPersonalityStats.FL)
        {
            return "L(F)";
        }
        else if (stat == EnumPersonalityStats.FDB)
        {
            return "DB(F)";
        }
        else if (stat == EnumPersonalityStats.FNB)
        {
            return "NB(F)";
        }
        else if (stat == EnumPersonalityStats.NL)
        {
            return "L(N)";
        }
        else if (stat == EnumPersonalityStats.NNB)
        {
            return "NB(N)";
        }
        else if (stat == EnumPersonalityStats.NDB)
        {
            return "DB(N)";
        }
        return "";
    }

    private static EnumPersonalityStats TranslatePersonalityStringToEnum(string target)
    {
        if (target == "L(A)")
        {
            return EnumPersonalityStats.L;
        }
        else if (target == "DB(A)")
        {
            return EnumPersonalityStats.DB;
        }
        else if (target == "NB(A)")
        {
            return EnumPersonalityStats.NB;
        }
        else if (target == "L(F)")
        {
            return EnumPersonalityStats.FL;
        }
        else if (target == "DB(F)")
        {
            return EnumPersonalityStats.FDB;
        }
        else if (target == "NB(F)")
        {
            return EnumPersonalityStats.FNB;
        }
        else if (target == "L(N)")
        {
            return EnumPersonalityStats.NL;
        }
        else if (target == "DB(N)")
        {
            return EnumPersonalityStats.NDB;
        }
        else if (target == "NB(N)")
        {
            return EnumPersonalityStats.NNB;
        }
        
        throw new ArgumentException($"Unknown target: {target}");
    }

    // Helper method to split arguments while handling nested parentheses
    private static string[] SplitArguments(string args)
    {
        var parts = new List<string>();
        int depth = 0;
        string currentPart = "";

        for (int i = 0; i < args.Length; i++)
        {
            char c = args[i];

            if (c == ',' && depth == 0)
            {
                parts.Add(currentPart.Trim());
                currentPart = "";
            }
            else
            {
                currentPart += c;

                if (c == '(') depth++;
                if (c == ')') depth--;
            }
        }

        if (currentPart.Length > 0)
            parts.Add(currentPart.Trim());

        return parts.ToArray();

    }
    /// <summary>
    /// Finds the matching closing parenthesis for a given opening parenthesis.
    /// </summary>
    private static int FindMatchingParenthesis(string formula, int openParenIndex)
    {
        int balance = 1;
        for (int i = openParenIndex + 1; i < formula.Length; i++)
        {
            if (formula[i] == '(') balance++;
            if (formula[i] == ')') balance--;
            if (balance == 0) return i;
        }
        throw new Exception("Unmatched parenthesis in formula.");
    }


    //Adjust change based on starting value
    public static double ScaleSurvivalStatChange(double delta, double current, double max = 100)
    {
        return delta * (1 + (max - current) / max);
    }

    public static double RiskAdjustment(double changeValue, double riskAversionLevel)
    {
        return changeValue * riskAversionLevel/40;
    }

    public static float LearningRateAdjustment(double learningRate, int habitCounter, double lambda = 0.1, double beta = 0.5)
    {
        //learningRate: inital LR
        //habitCounter: number of times the decision has been made
        //lambda: decay rate, beta: shape of the decay curve
        return (float)(learningRate / Math.Pow(1.0 + lambda * habitCounter, beta));
    }

    public static double ScaleAndRiskAdjust(double value, double stat, double riskAversion)
    {
        double scaled = ScaleSurvivalStatChange(value, stat);

        if (scaled < 0)
            scaled = RiskAdjustment(scaled, riskAversion);

        return scaled;
    }

    // Ni decision making: scores every perspective of a decision and tracks the best (largest positive)
    // and worst (largest negative) predicted change.
    public static DMReturnPredictorCalculations CalculateSimplePositiveAndNegativePredictorChange(
        RelationshipValues modR, List<Perspective> perspectives, EnumPersonalityStats targetStat, AllStats allInitialStats, int habitCountDecision,
        CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode, bool isSiOrNiCrave)
    {
        CharacterPsyche psyche = agent.characterPsyche;

        double largestPositivePredictorValue = double.MinValue;
        double largestPositivePredictorChange = double.MinValue;

        // 0 = no downside found. Only a change below 0 counts as a risk, so a decision with
        // purely positive outcomes is never treated as risky.
        double largestNegativePredictorChange = 0;
        double largestNegativePredictorValue = 0; // only meaningful if negativePerspective != null

        Perspective positivePerspective = null;
        Perspective negativePerspective = null; // stays null when there is no downside
        EnumPersonalityStats largestPositivePredictorStat = targetStat; // Default to the target stat
        EnumPersonalityStats largestNegativePredictorStat = targetStat; // Default to the target stat

        string targetStatString = TranslateEnumToString(targetStat);

        // Perspectives on the target stat always come first, then the rest are ordered by habit
        List<Perspective> sortedHabitPerspectives = perspectives
            .OrderByDescending(p => p.Target == targetStatString)
            .ThenByDescending(p => p.HabitCounter)
            .ToList();

        // The character can only evaluate PerspectiveAbility perspectives with their formulas.
        // The iteration at i == PerspectiveAbility is the fallback: instead of running a formula,
        // it uses the decision node's ModR for the target stat.
        // (The fallback only runs when there are more perspectives than the character can evaluate.)
        for (int i = 0; i < sortedHabitPerspectives.Count && i <= psyche.PerspectiveAbility; i++)
        {
            bool isFallback = i == psyche.PerspectiveAbility;

            // In the fallback this is the first perspective beyond the ability limit. It is only used
            // for attribution so downstream code reading positivePerspective.Name never hits a null.
            Perspective perspective = sortedHabitPerspectives[i];

            string target;
            double predictorValue;   // Expected stat value after the decision (start + change)
            double changeValue;      // Raw expected change, before survival scaling, opportunism, and habit

            if (isFallback)
            {
                // Fallback: use the decision's ModR on the target stat
                target = targetStatString;

                switch (target)
                {
                    case "L(A)": changeValue = modR.LivelihoodValue; break;
                    case "DB(A)": changeValue = modR.DefensiveBelongingValue; break;
                    case "NB(A)": changeValue = modR.NurtureBelongingValue; break;
                    default: continue; // ModR only exists for the character's own stats right now
                }

                predictorValue = changeValue + allInitialStats.StatOfInterest(target);
            }
            else
            {
                // Normal path: run the perspective's formula
                target = perspective.Target;
                (predictorValue, changeValue) = Translate_String_To_Formula_Calculations(
                    perspective.Predictor, perspective.Target, agent, env, envInAgentRPTNode);
            }

            // Stat value before the decision, so each adjustment below is only added once
            double startingValue = predictorValue - changeValue;

            // Scale the change by how low the stat currently is (lower stat = bigger swing)
            double adjustedChangeValue = ScaleSurvivalStatChange(changeValue, allInitialStats.StatOfInterest(target));

            // Opportunism: only on non-target stats, for Si/Ni cravings (remove the second condition to apply everywhere)
            if (isSiOrNiCrave && target != targetStatString)
            {
                adjustedChangeValue = OpportunismAdjustment(adjustedChangeValue, psyche.OpportunismLevel);
            }

            // Habit from the decision, plus the perspective's own habit only when a real perspective was
            // evaluated (the fallback has no perspective of its own, matching the complex version)
            double totalHabitContribution = HabitContribution(habitCountDecision, psyche.MaxHabitCounter, psyche.HabitualTendencies);
            if (!isFallback)
            {
                totalHabitContribution += HabitContribution(perspective.HabitCounter, psyche.MaxHabitCounter, psyche.HabitualTendencies);
            }

            // Habit softens risks and boosts rewards, so it is added to the change either way
            double adjustedChangeWithHabit = adjustedChangeValue + totalHabitContribution;

            // Start + adjusted change, so the raw change isn't counted twice
            double predictorValueWithHabit = startingValue + adjustedChangeWithHabit;

            Debug.Log(perspective.Name + (isFallback ? " (ModR fallback)" : "") +
                " raw change: " + changeValue + " adjusted change with habit: " + adjustedChangeWithHabit +
                " predictor value: " + predictorValueWithHabit);

            // Track the best perspective
            if (adjustedChangeWithHabit > largestPositivePredictorChange)
            {
                largestPositivePredictorValue = predictorValueWithHabit;
                largestPositivePredictorChange = adjustedChangeWithHabit;
                positivePerspective = perspective;
                largestPositivePredictorStat = TranslatePersonalityStringToEnum(target);
            }

            // Track the worst perspective. Strictly below 0, so only real downsides register
            if (adjustedChangeWithHabit < largestNegativePredictorChange)
            {
                largestNegativePredictorValue = predictorValueWithHabit;
                largestNegativePredictorChange = adjustedChangeWithHabit;
                negativePerspective = perspective;
                largestNegativePredictorStat = TranslatePersonalityStringToEnum(target);
            }
        }

        DMReturnPredictorCalculations returnValues = new();
        returnValues.SetPredictorValues(largestPositivePredictorValue, largestNegativePredictorValue);
        returnValues.SetChangeValues(largestPositivePredictorChange, largestNegativePredictorChange);
        returnValues.SetPerspectives(positivePerspective, negativePerspective);
        returnValues.SetPersonalityStats(largestPositivePredictorStat, largestNegativePredictorStat);

        return returnValues;
    }

    // Maps the target string to the goal's ModR change. ModR only exists for the character's own stats right now.
    private static bool TryGetModRChange(RelationshipValues modR, string target, out double change)
    {
        switch (target)
        {
            case "L(A)": change = modR.LivelihoodValue; return true;
            case "DB(A)": change = modR.DefensiveBelongingValue; return true;
            case "NB(A)": change = modR.NurtureBelongingValue; return true;
            default: change = 0; return false;
        }
    }

    // Ni decision making for multi-step (complex) goals: scores the overall goal's perspectives and the
    // current step's perspectives, tracking the best (largest positive) and worst (largest negative) change.
    public static DMReturnPredictorCalculations CalculateComplexPositiveAndNegativePredictorChange(
        RelationshipValues goalModR, DecisionSO decisionSO, EnumPersonalityStats targetStat, AllStats allInitialStats, int habitCountDecision,
        CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode, bool isSiOrNiCrave)
    {
        CharacterPsyche psyche = agent.characterPsyche;

        double largestPositivePredictorValue = double.MinValue;
        double largestNegativePredictorValue = double.MaxValue;
        double largestPositivePredictorChange = double.MinValue;
        double largestNegativePredictorChange = 0;   // 0 = no downside found (see risk-tracking note)
        EnumPersonalityStats largestPositivePredictorStat = targetStat; // Default to the target stat
        EnumPersonalityStats largestNegativePredictorStat = targetStat; // Default to the target stat
        Perspective positivePerspective = null;
        Perspective negativePerspective = null;

        string targetStatString = TranslateEnumToString(targetStat);

        // Records a scored perspective if it is the new best or worst
        void Track(double change, double predictorValue, Perspective perspective, string target)
        {
            if (change > largestPositivePredictorChange)
            {
                largestPositivePredictorValue = predictorValue;
                largestPositivePredictorChange = change;
                positivePerspective = perspective;
                largestPositivePredictorStat = TranslatePersonalityStringToEnum(target);
            }

            if (change < largestNegativePredictorChange)
            {
                largestNegativePredictorValue = predictorValue;
                largestNegativePredictorChange = change;
                negativePerspective = perspective;
                largestNegativePredictorStat = TranslatePersonalityStringToEnum(target);
            }
        }

        // Habit from the decision plus (when there is a real perspective) the perspective itself
        double Habit(Perspective perspective)
        {
            double habit = HabitContribution(habitCountDecision, psyche.MaxHabitCounter, psyche.HabitualTendencies);
            if (perspective != null)
                habit += HabitContribution(perspective.HabitCounter, psyche.MaxHabitCounter, psyche.HabitualTendencies);
            return habit;
        }

        // Which step of the complex goal the character is on (remembered between calls)
        int stepCount = decisionSO.ComplexGoalListOfDecisions.Count;
        if (stepCount == 0)
            throw new ArgumentException($"Complex decision '{decisionSO.name}' has no steps in ComplexGoalListOfDecisions.");

        int complexGoalStep = 0;
        if (psyche.Decision_Step_Tracker.TryGetValue(decisionSO, out int step))
            complexGoalStep = step;
        else
            psyche.Decision_Step_Tracker[decisionSO] = 0;
        complexGoalStep = Math.Max(0, Math.Min(complexGoalStep, stepCount - 1)); // guard a stale step

        // Overall goal perspectives and the perspectives of the step the character is currently on.
        // Perspectives on the target stat sort first, then by habit.
        List<Perspective> sortedGoalPerspectives = decisionSO.Perspectives
            .OrderByDescending(p => p.Target == targetStatString)
            .ThenByDescending(p => p.HabitCounter).ToList();
        List<Perspective> sortedActionPerspectives = decisionSO.ComplexGoalListOfDecisions[complexGoalStep].Perspectives
            .OrderByDescending(p => p.Target == targetStatString)
            .ThenByDescending(p => p.HabitCounter).ToList();

        // Progress math doesn't depend on which perspective is being scored, so compute it once.
        // Higher self-efficacy = fewer steps perceived (floored at 1 so it can't hit 0 and divide by zero).
        double selfEfficacyScore = (100 - psyche.SelfEfficacy * 150 / 100 + 50) / 100;
        double totalStepsPerceived = Math.Max(1.0, stepCount * selfEfficacyScore);
        // The closer they feel to the goal, the more enticing it is
        double progressPerceived = Math.Min((complexGoalStep + 1) / totalStepsPerceived, 1.0);
        // Flat bonus for how much they care about progress
        double progressBonus = psyche.ProgressInclination / totalStepsPerceived;

        // ---- GOAL PERSPECTIVES ----
        // Scores up to PerspectiveAbility perspectives with their formulas. The last iteration (i == goalLimit)
        // always runs as the fallback: it uses the goal's ModR on the target stat, so the goal itself is
        // always considered even if the character can't evaluate every perspective.
        int goalLimit = Math.Min(sortedGoalPerspectives.Count, psyche.PerspectiveAbility);
        for (int i = 0; i <= goalLimit; i++)
        {
            bool isFallback = i == goalLimit;

            // In the fallback there's no real perspective: the first one is only used for attribution,
            // so downstream code that reads positivePerspective.Name doesn't hit a null (its habit isn't counted).
            Perspective perspective = isFallback
                ? (sortedGoalPerspectives.Count > 0 ? sortedGoalPerspectives[0] : null)
                : sortedGoalPerspectives[i];

            string target;
            double predictorValue;   // Expected stat value after the decision (start + change)
            double changeValue;      // Raw expected change

            if (isFallback)
            {
                target = targetStatString;
                if (!TryGetModRChange(goalModR, target, out changeValue)) continue;
                predictorValue = changeValue + allInitialStats.StatOfInterest(target);
            }
            else
            {
                target = perspective.Target;
                (predictorValue, changeValue) = Translate_String_To_Formula_Calculations(
                    perspective.Predictor, perspective.Target, agent, env, envInAgentRPTNode);
            }

            // Stat value before the decision, so each adjustment below is only added once
            double startingValue = predictorValue - changeValue;

            // Lower stat = bigger swing
            double adjustedChange = ScaleSurvivalStatChange(changeValue, allInitialStats.StatOfInterest(target));

            // Weight by perceived progress toward the goal and add the progress bonus
            double goalAdjustedChange = adjustedChange * progressPerceived + progressBonus;

            // Habit softens risks and boosts rewards, so it is added either way
            double goalAdjustedChangeWithHabit = goalAdjustedChange + Habit(isFallback ? null : perspective);

            Debug.Log("Goal perspective: " + perspective?.Name + (isFallback ? " (ModR fallback)" : "") +
                " Raw change: " + changeValue + " Adjusted change with progress + habit: " + goalAdjustedChangeWithHabit);

            Track(goalAdjustedChangeWithHabit, startingValue + goalAdjustedChangeWithHabit, perspective, target);
        }

        // ---- ACTION PERSPECTIVES (current step) ----
        // Same idea, but the ModR fallback only runs if the character can't evaluate every perspective
        // (same rule as the simple version), and there is no progress weighting.
        for (int i = 0; i < sortedActionPerspectives.Count && i <= psyche.PerspectiveAbility; i++)
        {
            bool isFallback = i == psyche.PerspectiveAbility;
            Perspective perspective = sortedActionPerspectives[i]; // in the fallback: attribution only

            string target;
            double predictorValue;
            double changeValue;

            if (isFallback)
            {
                // The goal's ModR, as before
                target = targetStatString;
                if (!TryGetModRChange(goalModR, target, out changeValue)) continue;
                predictorValue = changeValue + allInitialStats.StatOfInterest(target);
            }
            else
            {
                target = perspective.Target;
                (predictorValue, changeValue) = Translate_String_To_Formula_Calculations(
                    perspective.Predictor, perspective.Target, agent, env, envInAgentRPTNode);
            }

            double startingValue = predictorValue - changeValue;

            double adjustedChange = ScaleSurvivalStatChange(changeValue, allInitialStats.StatOfInterest(target));

            // Opportunism: only on non-target stats, for Si/Ni cravings
            if (isSiOrNiCrave && target != targetStatString)
            {
                adjustedChange = OpportunismAdjustment(adjustedChange, psyche.OpportunismLevel);
            }

            double adjustedChangeWithHabit = adjustedChange + Habit(isFallback ? null : perspective);

            Debug.Log("Action perspective: " + perspective.Name + (isFallback ? " (ModR fallback)" : "") +
                " Raw change: " + changeValue + " Adjusted change with habit: " + adjustedChangeWithHabit);

            Track(adjustedChangeWithHabit, startingValue + adjustedChangeWithHabit, perspective, target);
        }

        DMReturnPredictorCalculations returnValues = new DMReturnPredictorCalculations();
        returnValues.SetPredictorValues(largestPositivePredictorValue, largestNegativePredictorValue);
        returnValues.SetChangeValues(largestPositivePredictorChange, largestNegativePredictorChange);
        returnValues.SetPerspectives(positivePerspective, negativePerspective);
        returnValues.SetPersonalityStats(largestPositivePredictorStat, largestNegativePredictorStat);

        return returnValues;
    }

    public static double OpportunismAdjustment(double stat, double opportunismLevel)
    {
        return stat * opportunismLevel / 50;
    }

    public static double HabitContribution(int habitCounter, int maxHabitCounter, double habitualTendencies)
    {
        double habitContribution = (double)habitCounter / (double)maxHabitCounter * habitualTendencies;
        return habitContribution;
    }

    public static (double predictor, double change) Translate_String_To_Formula_Calculations(
    string formula, string target, CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode)
    {
        formula = ResolveTerms(formula, agent, env, envInAgentRPTNode);
        formula = EvaluateCustomFunctionsUntilDone(formula);
        double predictorValue = EvaluateBasicExpression(formula);

        target = ResolveTerms(target, agent, env, envInAgentRPTNode);
        double targetValue = EvaluateBasicExpression(target);

        return (predictor: predictorValue, change: predictorValue - targetValue);
    }

    private static string ResolveTerms(string s, CharacterMainCPort agent, CharacterMainCPort env, NeScenarioNode envInAgentRPTNode)
    {
        // Order matters: Emp, then complex (contains simple-looking L(A)), then simple, then ScaleChg
        s = RegexReplaceLoop(s, EmpTermRegex, m => Num(ParseEmpTerm(m, agent, env, envInAgentRPTNode)));
        s = RegexReplaceLoop(s, ComplexTermRegex, m => Num(ParseComplexTerm(m, agent, env, envInAgentRPTNode)));
        s = RegexReplaceLoop(s, SimpleTermRegex, m => Num(ParseSimpleTerm(m, agent, env)));
        s = RegexReplaceLoop(s, ScaleChgRegex, m => Num(ParseScaleChangeTerm(m)));
        return s;
    }

    private static string RegexReplaceLoop(string input, Regex regex, Func<Match, string> replacer)
    {
        string result = input;
        while (regex.IsMatch(result))
        {
            result = regex.Replace(result, new MatchEvaluator(replacer));
        }
        return result;
    }


    public static double CalculateTargetAdjustedEmpathyPRStat(double empathyLevel, double individualPRScale)
    {
        return 1 + (10 - empathyLevel) / 3 + (1 - individualPRScale);
    }

}
