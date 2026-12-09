using UnityEngine;
using UnityEngine.Events;
using System;
using System.Collections.Generic;
using System.Collections;
using TMPro;
using UnityEngine.InputSystem;

[DisallowMultipleComponent]
public class QuestRunner : MonoBehaviour
{
    [NonSerialized] public Quests quest;
    [NonSerialized] public Quests.Objective objective;

    [SerializeField] private Quests achievementTrack;
    [SerializeField] private Canvas achievementDone;
    [SerializeField] private float achivementDisplay = 3f;
    [SerializeField] private TMP_Text achievementText;
    
    [SerializeField] private UnityEngine.UI.Image questHolder;
    [SerializeField] private TMP_Text questText;

    private readonly Queue<Quests> achievementQueue = new Queue<Quests>();
    private readonly HashSet<Quests> trackedAchievements = new HashSet<Quests>();
    private bool achievementComplete;
    private InputAction questAction; //-- R or d-pad down shows/hides the quest box
    private const string EarnedNamesKey = "achievements.earned"; //-- earned achievement names, listed in Settings
    public static string EarnedAchievementNames => PlayerPrefs.GetString(EarnedNamesKey);

    [Header("Achievement Animation")]
    [SerializeField, Min(0.01f)] private float spinDuration = 0.4f;
    [SerializeField, Min(0.01f)] private float settleDuration = 0.15f;
    [SerializeField, Min(1f)] private float overshootScale = 1.15f;

    [Serializable]
    public class Process {
        public UnityEvent start = new UnityEvent();
        public UnityEvent during = new UnityEvent();
        public UnityEvent end = new UnityEvent();
    }
    [SerializeField] private Dictionary<Quests, Process> process;

    private void Awake()
    {
        if (achievementDone != null)
        {
            achievementDone.enabled = false;
            //-- the popup canvas sits inside the GUI canvas, so turning it off alone doesn't hide the text
            if (achievementText != null) achievementText.enabled = false;
        }
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        var input = FindAnyObjectByType<PlayerInput>();
        if (input != null) questAction = input.actions.FindAction("Player/Quests");

        if (achievementTrack != null && achievementDone != null)
        {
            StartQuest(achievementTrack);
        }
    }

    void Update()
    {
        //-- not while paused, d-pad down also moves through the pause menu
        //-- https://discussions.unity.com/t/hide-show-my-gui-inventory-with-input/945894
        if (Time.timeScale > 0f && questAction?.WasPressedThisFrame() == true && questText != null)
        {
            bool showQuest = !questText.enabled;

            questText.enabled = showQuest;

            if (questHolder != null)
            {
                questHolder.enabled = showQuest;
            }
        }
    }

    public void StartQuest(Quests quest)
    {
        achievementComplete = false;

        this.quest = quest;
        CurrentObjective(0);
        HandleProcess(this.quest, Quests.ProcessType.Start);

        if (achievementTrack != null && this.quest == achievementTrack)
        {
            return;
        }

        Scoring.AddValue($"quest.{this.quest.questId.ToLowerInvariant()}.started", 1);
        Scoring.AddValue($"quests_started", 1);
    }

    public void SetQuest(Quests newQuest)
    {
        quest = newQuest;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        if (achievementDone != null && achievementComplete)  // Stops checking achievements upon completion.
        {
            return;
        }

        if (quest == null) return;

        HandleProcess(quest, Quests.ProcessType.During);

        bool progress = objective.endCon.Count > 0; //returns true as long as an end con exists
        foreach (var con in objective.endCon) //con is the pairing
        {
            if (Scoring.FindValue(con.Key) < objective.endCon[con.Key])
            {
                progress = false; //Forces false if any end con isn't fulfilled
            }
        }
        if (progress)
        {
            ProgressQuest(quest);
        }
    }

    private void OnEnable()
    {
        Quests.process += HandleProcess;
    }

    private void OnDisable()
    {
        Quests.process -= HandleProcess;
    }

    private void HandleProcess(Quests quest, Quests.ProcessType phase)
    {
        if (process == null) return;

        var currentQuest = process.GetValueOrDefault<Quests, Process>(quest);

        if (currentQuest == null) return;

        switch (phase)
        {
            case Quests.ProcessType.Start:
                currentQuest.start.Invoke();
                break;
            case Quests.ProcessType.During:
                currentQuest.during.Invoke();
                break;
            case Quests.ProcessType.End:
                currentQuest.end.Invoke();
                break;
        }
    }
    public void CurrentObjective(int index)
    {
        objective = quest.objectiveChain[index];
    }

    public void ProgressQuest(Quests quest)
    {
        //Add Objective Rewards here
        int nextIndex = quest.objectiveChain.IndexOf(objective) + 1;
        if (nextIndex >= quest.objectiveChain.Count)
        {
            if (achievementDone != null && !achievementComplete)
            {
                achievementComplete = true;
                StartCoroutine(showAchievement());
            }

            HandleProcess(quest, Quests.ProcessType.End);
        } else
        {
            CurrentObjective(nextIndex);
        }
    }

    public void UpdateDisplayText(TMP_Text textBox)
    {
        textBox.text = $"{quest.questName}:\n{objective.description}";
    }

    public void TrackAchievement(Quests achievement, Action<Quests> onCompleted)
    {
        //-- skip achievements already earned in an earlier run
        if (PlayerPrefs.HasKey($"achievement.{achievement.questId}") || !trackedAchievements.Add(achievement))
        {
            return;
        }

        StartCoroutine(TrackAchievementProgress(achievement, onCompleted));
    }

    private IEnumerator TrackAchievementProgress(Quests achievement, Action<Quests> onCompleted)
    {
        foreach (var achievementObjective in achievement.objectiveChain)
        {
            bool objectiveCompleted = false;

            while (!objectiveCompleted)
            {
                objectiveCompleted = true;

                foreach (var condition in achievementObjective.endCon)
                {
                    if (Scoring.FindValue(condition.Key) < condition.Value)
                    {
                        objectiveCompleted = false;
                        break;
                    }
                }

                if (!objectiveCompleted)
                {
                    yield return null;
                }
            }
        }

        //-- save it so it stays earned and shows up in Settings
        //-- https://discussions.unity.com/t/how-to-save-achievments-in-game/27321
        string earned = EarnedAchievementNames;
        PlayerPrefs.SetString(EarnedNamesKey, string.IsNullOrEmpty(earned) ? achievement.questName : $"{earned}\n{achievement.questName}");
        PlayerPrefs.SetInt($"achievement.{achievement.questId}", 1);
        PlayerPrefs.Save();
        onCompleted?.Invoke(achievement);
        if (achievementDone != null && achievementText != null) QueueAchievement(achievement);
    }

    private void QueueAchievement(Quests achievement)
    {
        achievementQueue.Enqueue(achievement);

        if (!achievementComplete)
        {
            achievementComplete = true;
            StartCoroutine(showAchievement());
        }
    }

    private IEnumerator showAchievement()
    {
        RectTransform textRect = achievementText.rectTransform;

        Vector3 originalScale = textRect.localScale;
        Quaternion originalRotation = textRect.localRotation;

        while (achievementQueue.Count > 0)
        {
            Quests achievement = achievementQueue.Dequeue();
            achievementText.text = $"{achievement.questName} acquired!";

            textRect.localScale = Vector3.zero;
            textRect.localRotation = originalRotation;
            achievementDone.enabled = true;
            achievementText.enabled = true;

            yield return AnimateAchievement(
                textRect, originalScale, originalRotation,
                0f, overshootScale,
                0f, 360f,
                spinDuration
            );

            yield return AnimateAchievement(
                textRect, originalScale, originalRotation,
                overshootScale, 1f,
                360f, 360f,
                settleDuration
            );

            yield return new WaitForSecondsRealtime(achivementDisplay);

            yield return AnimateAchievement(
                textRect, originalScale, originalRotation,
                1f, overshootScale,
                360f, 360f,
                settleDuration
            );

            yield return AnimateAchievement(
                textRect, originalScale, originalRotation,
                overshootScale, 0f,
                360f, 0f,
                spinDuration
            );

            achievementDone.enabled = false;
            achievementText.enabled = false;

            textRect.localScale = originalScale;
            textRect.localRotation = originalRotation;

            yield return new WaitForSecondsRealtime(0.25f);
        }

        achievementComplete = false;
    }

    private IEnumerator AnimateAchievement(
        RectTransform rect, Vector3 originalScale, Quaternion originalRotation, float startScale, float endScale,
        float startAngle, float endAngle, float duration
        )
    {
        float timeElapsed = 0f;

        while (timeElapsed < duration)
        {
            float progress = timeElapsed / duration;
            float easedProgress = Mathf.SmoothStep(0f, 1f, progress);

            float scale = Mathf.Lerp(startScale, endScale, easedProgress);
            float angle = Mathf.Lerp(startAngle, endAngle, easedProgress);

            rect.localScale = originalScale * scale;
            rect.localRotation = originalRotation * Quaternion.Euler(0f, 0f, angle);

            timeElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        rect.localScale = originalScale * endScale;
        rect.localRotation = originalRotation * Quaternion.Euler(0f, 0f, endAngle);
    }
}
