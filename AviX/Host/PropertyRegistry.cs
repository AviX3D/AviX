// =====================================================================================================
//  Noms des proprietes et actions SimHub.
//
//  SimHub affiche une propriete sous "<NomDuType>.<nom>", ou <NomDuType> est le NOM DU TYPE passe a
//  PluginManager.AttachDelegate / AddProperty / AddAction (et non le [PluginName]) :
//   - PluginManager.AttachDelegate(nom, typeof(X), Func<T>) existe :
//       https://github.com/derrickmoeller/PostItNoteRacing (PostItNoteRacing.Plugin/PostItNoteRacing.cs)
//   - PluginManager.AddAction(nom, Type, Action<PluginManager,string>) existe :
//       https://github.com/sjdawson/TruckSimulatorPlugin (TruckSimulatorPlugin.cs) ; https://github.com/viper4gh/SimHub-Plugin-CalcLngWheelSlip
//   - le prefixe vient du Type : TruckSimulatorPlugin ([PluginName("Truck Simulator Plugin")], AddProperty(nom, GetType(), ...))
//       documente la propriete "TruckSimulatorPlugin.Engine.Starting" (https://sjdawson.gitbook.io/trucksimulatorplugin/features/engine) ;
//       la Button Box AVIX ([PluginName("AVIX Button Box")], classe AvixButtonBoxPlugin) donne [AvixButtonBoxPlugin.B01_Couleur].
//   - NON CONFIRME : qu'un Type qui n'est PAS la classe du plugin charge soit accepte. Tous les exemples trouves passent la
//     classe du plugin. D'ou : chaque enregistrement "historique" est protege (try/catch) et, par defaut, la suite publie
//     AUSSI les nouveaux noms "AviX.<Module>.<nom>" (via l'extension this.AttachDelegate, chemin deja eprouve).
//   - Les surcharges "avec Type" sont appelees PAR REFLEXION (LegacyApi ci-dessous) : si une version de SimHub ne les a pas
//     (ou les a sous une autre forme, ex. AddAction<T>(nom, action) vu dans PostItNoteRacing), la COMPILATION ne casse pas ;
//     a l'execution on essaie les formes connues, sinon repli sur les nouveaux noms.
// =====================================================================================================
using System;
using System.Collections.Generic;
using System.Reflection;
using SimHub.Plugins;

namespace Avix.Suite
{
    /// <summary>Quels noms publier. Le changement s'applique au prochain demarrage de SimHub.</summary>
    public enum PropertyNaming
    {
        /// <summary>Historiques (AvixButtonBoxPlugin.xxx) ET nouveaux (AviX.ButtonBox.xxx). Defaut.</summary>
        Both = 0,
        /// <summary>Seulement les historiques (si un nom historique est refuse par SimHub, le nouveau est publie a la place).</summary>
        LegacyOnly = 1,
        /// <summary>Seulement les nouveaux (apres avoir mis a jour les profils avec le script fourni).</summary>
        NewOnly = 2,
    }

    internal sealed class PropertyRegistry
    {
        public const string NewPrefixType = "AviX";

        readonly AviX _suite;   // type concret : les extensions SimHub s'appliquent quelle que soit l'interface visee
        readonly PropertyNaming _naming;
        readonly object _lock = new object();
        readonly Dictionary<string, object> _slots = new Dictionary<string, object>();

        public int LegacyOk, LegacyFailed, NewOk, NewFailed;
        public string LastLegacyError = "";
        /// <summary>Noms complets reellement declares (pour l'onglet General et les tests).</summary>
        public readonly List<string> Declared = new List<string>();

        public PropertyRegistry(AviX suite, PropertyNaming naming)
        {
            _suite = suite; _naming = naming;
        }

        public PropertyNaming Naming { get { return _naming; } }

        public static string LegacyName(IAvixModule m, string name) { return m.LegacyType.Name + "." + name; }
        public static string NewName(IAvixModule m, string name) { return NewPrefixType + "." + m.Id + "." + name; }

        /// <summary>Ancien nom s'il a ete publie, sinon le nouveau, sinon (rien de publie) l'ancien nom par defaut.</summary>
        public string PublishedName(IAvixModule m, string name)
        {
            lock (_lock)
            {
                if (m.LegacyType != null && Declared.Contains(LegacyName(m, name))) return LegacyName(m, name);
                if (Declared.Contains(NewName(m, name))) return NewName(m, name);
            }
            return m.LegacyType != null ? LegacyName(m, name) : NewName(m, name);
        }

        sealed class Slot<T>
        {
            public volatile Func<T> Provider;
            public T Get()
            {
                try { var p = Provider; return p == null ? default(T) : p(); }
                catch (Exception) { return default(T); }   // une propriete ne doit jamais faire planter SimHub
            }
        }

        sealed class ActionSlot
        {
            public volatile Action<PluginManager, string> Action;
        }

        /// <summary>Declare la propriete une seule fois ; un nouvel Init du module ne fait que rebrancher la fonction.</summary>
        public void AttachDelegate<T>(IAvixModule module, string name, Func<T> provider)
        {
            Slot<T> slot;
            lock (_lock)
            {
                string key = module.Id + "|P|" + name;
                object o;
                if (_slots.TryGetValue(key, out o))
                {
                    var existing = o as Slot<T>;
                    if (existing != null) existing.Provider = provider;
                    else SuiteLog.Error(module.Title + " : la propriete " + name + " a change de type, redemarre SimHub.");
                    return;
                }
                slot = new Slot<T> { Provider = provider };
                _slots[key] = slot;
            }
            Func<T> safe = slot.Get;
            Declare(module, name, false,
                () => LegacyApi.AttachDelegate(_suite.PluginManager, name, module.LegacyType, safe),
                () => _suite.AttachDelegate(module.Id + "." + name, safe));
        }

        public void AddAction(IAvixModule module, string name, Action<PluginManager, string> action)
        {
            ActionSlot slot;
            lock (_lock)
            {
                string key = module.Id + "|A|" + name;
                object o;
                if (_slots.TryGetValue(key, out o)) { ((ActionSlot)o).Action = action; return; }
                slot = new ActionSlot { Action = action };
                _slots[key] = slot;
            }
            Action<PluginManager, string> safe = (pm, n) =>
            {
                if (!module.Enabled) return;               // module arrete : l'action ne fait rien
                try { var a = slot.Action; if (a != null) a(pm, n); }
                catch (Exception ex) { SuiteLog.Error(module.Title + " : action " + name + " : " + ex.Message); }
            };
            Declare(module, name, true,
                () => LegacyApi.AddAction(_suite.PluginManager, name, module.LegacyType, safe),
                () => _suite.AddAction(module.Id + "." + name, safe));
        }

        void Declare(IAvixModule module, string name, bool isAction, Action legacy, Action modern)
        {
            bool wantLegacy = _naming != PropertyNaming.NewOnly && module.LegacyType != null;
            bool wantNew = _naming != PropertyNaming.LegacyOnly || module.LegacyType == null;
            string kind = isAction ? "action " : "";
            if (wantLegacy)
            {
                try
                {
                    legacy();
                    lock (_lock) { LegacyOk++; Declared.Add(kind + LegacyName(module, name)); }
                }
                catch (Exception ex)
                {
                    lock (_lock) { LegacyFailed++; LastLegacyError = LegacyName(module, name) + " : " + ex.Message; }
                    SuiteLog.Error("nom historique refuse " + LegacyName(module, name) + " : " + ex.Message);
                    wantNew = true;                         // repli : le nouveau nom est publie quoi qu'il arrive
                }
            }
            if (wantNew)
            {
                try
                {
                    modern();
                    lock (_lock) { NewOk++; Declared.Add(kind + NewName(module, name)); }
                }
                catch (Exception ex)
                {
                    lock (_lock) NewFailed++;
                    SuiteLog.Error("nom refuse " + NewName(module, name) + " : " + ex.Message);
                }
            }
        }
    }

    /// <summary>
    /// Appels "avec Type" de PluginManager, resolus par reflexion (formes vues dans des plugins publics) :
    ///   AttachDelegate&lt;T&gt;(string, Type, Func&lt;T&gt;)   [PostItNoteRacing]       ou AttachDelegate(string, Type, Func&lt;object&gt;)
    ///   AddAction(string, Type, Action&lt;PluginManager,string&gt;)   [TruckSimulatorPlugin, CalcLngWheelSlip]
    ///   AddAction&lt;TPlugin&gt;(string, Action&lt;PluginManager,string&gt;)   [PostItNoteRacing] (refuse si TPlugin doit etre un IPlugin)
    /// Toute impossibilite leve une exception -> Declare() publie le nouveau nom a la place.
    /// </summary>
    internal static class LegacyApi
    {
        static readonly object Gate = new object();
        static bool _resolved;
        static MethodInfo _attachGeneric, _attachObject, _actionTyped, _actionGeneric;

        static void Resolve()
        {
            lock (Gate)
            {
                if (_resolved) return;
                foreach (var m in typeof(PluginManager).GetMethods(BindingFlags.Public | BindingFlags.Instance))
                {
                    var p = m.GetParameters();
                    if (m.Name == "AttachDelegate" && p.Length == 3 && p[0].ParameterType == typeof(string) && p[1].ParameterType == typeof(Type))
                    {
                        if (m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1) _attachGeneric = m;
                        else if (!m.IsGenericMethodDefinition && p[2].ParameterType == typeof(Func<object>)) _attachObject = m;
                    }
                    if (m.Name == "AddAction")
                    {
                        if (!m.IsGenericMethodDefinition && p.Length == 3 && p[0].ParameterType == typeof(string) && p[1].ParameterType == typeof(Type)
                            && p[2].ParameterType == typeof(Action<PluginManager, string>)) _actionTyped = m;
                        else if (m.IsGenericMethodDefinition && m.GetGenericArguments().Length == 1 && p.Length == 2 && p[0].ParameterType == typeof(string)
                            && p[1].ParameterType == typeof(Action<PluginManager, string>)) _actionGeneric = m;
                    }
                }
                _resolved = true;
                SuiteLog.Info("API SimHub pour les noms historiques : AttachDelegate<T>(nom,Type,..)=" + (_attachGeneric != null)
                    + ", AttachDelegate(nom,Type,Func<object>)=" + (_attachObject != null) + ", AddAction(nom,Type,..)=" + (_actionTyped != null)
                    + ", AddAction<T>(nom,..)=" + (_actionGeneric != null));
            }
        }

        static void Call(MethodInfo m, object target, object[] args)
        {
            try { m.Invoke(target, args); }
            catch (TargetInvocationException ex) { throw ex.InnerException ?? ex; }
        }

        public static void AttachDelegate<T>(PluginManager pm, string name, Type type, Func<T> provider)
        {
            Resolve();
            if (_attachGeneric != null) { Call(_attachGeneric.MakeGenericMethod(typeof(T)), pm, new object[] { name, type, provider }); return; }
            if (_attachObject != null) { Func<object> f = () => provider(); Call(_attachObject, pm, new object[] { name, type, f }); return; }
            throw new MissingMethodException("PluginManager.AttachDelegate(nom, Type, ...) absent de cette version de SimHub");
        }

        public static void AddAction(PluginManager pm, string name, Type type, Action<PluginManager, string> action)
        {
            Resolve();
            if (_actionTyped != null) { Call(_actionTyped, pm, new object[] { name, type, action }); return; }
            if (_actionGeneric != null) { Call(_actionGeneric.MakeGenericMethod(type), pm, new object[] { name, action }); return; }
            throw new MissingMethodException("PluginManager.AddAction(nom, Type, ...) absent de cette version de SimHub");
        }
    }
}
