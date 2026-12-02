// STUB (verification uniquement). Usage reel confirme : SimHub.Logging.Current.Info("...")
// https://github.com/blekenbleu/SimHubPluginSdk/blob/main/Plugin.cs
// Pour les tests : les messages sont gardes dans StubLog.Lines.
namespace SimHub
{
    public class StubLog
    {
        public readonly System.Collections.Generic.List<string> Lines = new System.Collections.Generic.List<string>();
        void Add(string level, object m) { lock (Lines) Lines.Add(level + " " + m); }
        public void Info(object message) { Add("INFO", message); }
        public void Warn(object message) { Add("WARN", message); }
        public void Error(object message) { Add("ERROR", message); }
        public void Error(object message, System.Exception ex) { Add("ERROR", message + " " + ex); }
    }
    public static class Logging
    {
        public static StubLog Current { get; } = new StubLog();
    }
}
