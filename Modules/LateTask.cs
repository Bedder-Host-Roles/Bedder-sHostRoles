using System;
using System.Runtime.CompilerServices;

namespace BHR;

class LateTask
{
    public string name;
    public float timer;
    public bool shouldLog;
    public Action action;
    private static readonly List<LateTask> Tasks = [];
    public bool Run(float deltaTime)
    {
        timer -= deltaTime;
        if (timer <= 0)
        {
            action();
            return true;
        }
        return false;
    }

    // Added this to make copying coded from EHR easier
    public static LateTask New(Action action, float time, string name = "No Name Task", bool shoudLog = true, [CallerMemberName] string callerMethodName = "") => new(action, time, name, shoudLog, callerMethodName);
    
    public LateTask(Action action, float time, string name = "No Name Task", bool shoudLog = true, [CallerMemberName] string callerMethodName = "")
    {
        this.action = action;
        this.timer = time;
        if (name != "No Name Task")
            this.name = name;
        else
            this.name = callerMethodName + " Task";
        this.shouldLog = shoudLog;

        Tasks.Add(this);
        if (name != "" && shoudLog)
            Logger.Info("\"" + name + "\" is created", nameof(LateTask));
    }
    public static void Update(float deltaTime)
    {
        foreach (var task in Tasks.ToArray())
        {
            try
            {
                if (task.Run(deltaTime))
                {
                    if (task.name is not "" && task.shouldLog)
                        Logger.Info($"\"{task.name}\" is finished", nameof(LateTask));

                    Tasks.Remove(task);
                }
            }
            catch (Exception ex)
            {
                Logger.Error($"{ex.GetType()}: {ex.Message}  in \"{task.name}\"\n{ex.StackTrace}", nameof(LateTask) + ".Error", false);
                Tasks.Remove(task);
            }
        }
    }
}
