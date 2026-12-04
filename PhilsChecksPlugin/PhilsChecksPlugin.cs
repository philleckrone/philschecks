using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Paratext.PluginInterfaces;

namespace PhilsChecks
{
    /// <summary>
    /// Paratext plugin that adds Tools > Phils Custom (cms) Checks...: a list of the CMS checks the plugin
    /// carries, run through Paratext's own check window and runner, without copying them into the
    /// cms folder.
    /// </summary>
    public class PhilsChecksPlugin : IParatextStandalonePlugin
    {
        public const string PluginName = "Phils Custom (cms) Checks";
        public const string PublisherName = "Phil Leckrone (SIL)";

        /// <summary>The open window of each project (by project ID): a second click brings it to the front.</summary>
        private static readonly Dictionary<string, ChecksForm> OpenWindows = new Dictionary<string, ChecksForm>();

        private static CheckBundle bundle;
        private static ParatextCms cms;
        private static string cmsProblem;

        private IPluginHost host;

        /// <summary>The book Paratext last reported (menu click or VerseRefChanged); 0 = none yet.
        /// Used for "Current Book" when the project's text window is not found (1.7).</summary>
        private static int lastBook;
        private static bool followingRefs;

        public PhilsChecksPlugin()
        {
        }

        public PhilsChecksPlugin(IPluginHost host)
        {
            this.host = host;
        }

        public string Name
        {
            get { return PluginName; }
        }

        public Version Version
        {
            get { return new Version(Strings.ToolVersion); }
        }

        public string VersionString
        {
            get { return Strings.ToolVersion; }
        }

        public string Publisher
        {
            get { return PublisherName; }
        }

        public IEnumerable<PluginMenuEntry> PluginMenuEntries
        {
            get
            {
                var entry = new PluginMenuEntry(Strings.English_().MenuText, OnMenuClicked, PluginMenuLocation.ScrTextTools);
                entry.LocalizedTextNeeded += LocalizeMenuText;
                yield return entry;
            }
        }

        /// <summary>Menu text in Paratext's interface language; null keeps English.</summary>
        internal static string LocalizeMenuText(string defaultText, string locale)
        {
            return Strings.LanguageOf(locale) != Lang.English ? Strings.For(locale).MenuText : null;
        }

        public string GetDescription(string locale)
        {
            return Strings.For(locale).Description;
        }

        public IDataFileMerger GetMerger(IPluginHost pluginHost, string dataIdentifier)
        {
            return null;   // the plugin keeps no project data
        }

        private void OnMenuClicked(IPluginHost pluginHost, IParatextChildState state)
        {
            if (host == null) host = pluginHost;
            Strings strings = Strings.For(UiLocale(host));
            Exception error;
            string problem = OpenFor(state != null ? state.Project : null, state != null ? state.VerseRef : null, strings, null, out error);
            if (problem != null) Report(strings, problem, error);
        }

        /// <summary>Opens (or brings to the front) the project's list, with the check checkId selected when given
        /// (never run). The menu and External.Open (Publication Readiness) both come here. Null = opened, else the message.</summary>
        internal string OpenFor(IProject project, IVerseRef reference, Strings strings, string checkId, out Exception error)
        {
            error = null;
            try
            {
                if (project == null || project.IsResource) return strings.OpenProjectFirst;
                FollowReferences(reference);

                if (cms == null && cmsProblem == null) cms = ParatextCms.Load(out cmsProblem);
                if (cms == null) return string.Format(strings.NotSupported, cmsProblem);
                if (bundle == null) bundle = CheckBundle.FromPlugin();

                string id = project.ID ?? project.ShortName;
                ChecksForm open;
                if (OpenWindows.TryGetValue(id, out open) && !open.IsDisposed)
                {
                    if (open.WindowState == FormWindowState.Minimized) open.WindowState = FormWindowState.Normal;
                    if (!string.IsNullOrEmpty(checkId)) open.SelectCheck(checkId);
                    open.Activate();
                    return null;
                }
                var form = new ChecksForm(bundle, cms.ForProject(project, strings.Viewer(), () => lastBook), strings, project.ShortName);
                OpenWindows[id] = form;
                form.FormClosed += delegate
                {
                    OpenWindows.Remove(id);
                    form.Dispose();
                };
                if (!string.IsNullOrEmpty(checkId)) form.SelectCheck(checkId);
                form.Show();
                return null;
            }
            catch (Exception ex)
            {
                error = ex;
                return string.Format(strings.Error, ex.Message);
            }
        }

        /// <summary>Takes the book of the window the command came from, and follows later moves.</summary>
        private void FollowReferences(IVerseRef r)
        {
            try
            {
                if (r != null && r.BookNum > 0) lastBook = r.BookNum;
                if (!followingRefs && host != null)
                {
                    host.VerseRefChanged += OnVerseRefChanged;
                    followingRefs = true;
                }
            }
            catch (Exception) { }
        }

        private static void OnVerseRefChanged(IPluginHost sender, IVerseRef newReference, SyncReferenceGroup group)
        {
            if (newReference != null && newReference.BookNum > 0) lastBook = newReference.BookNum;
        }

        private void Report(Strings strings, string message, Exception ex)
        {
            try
            {
                if (host != null)
                    host.Log(this, message + (ex != null ? "\n" + ex : ""));
            }
            catch (Exception) { }
            MessageBox.Show(message, strings.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        private static string UiLocale(IPluginHost pluginHost)
        {
            try
            {
                if (pluginHost != null && pluginHost.UserSettings != null)
                    return pluginHost.UserSettings.UiLocale;
            }
            catch (Exception) { }
            return null;
        }
    }

    /// <summary>For Publication Readiness (1.14): a double-click on a Phil's tools line there opens this list on the
    /// project with that check selected (not run). Found by reflection by assembly and type name; keep the signature.</summary>
    public static class External
    {
        /// <summary>arg = the check's id in the bundle (toc_examiner, find_titles...), or null. Null = opened, else why not.</summary>
        public static string Open(IPluginHost host, IProject project, string locale, string arg)
        {
            var plugin = new PhilsChecksPlugin(host);
            Exception error;
            string problem = plugin.OpenFor(project, null, Strings.For(locale), arg, out error);
            if (problem != null && host != null)
            {
                try { host.Log(plugin, problem + (error != null ? "\n" + error : "")); }
                catch (Exception) { }
            }
            return problem;
        }
    }
}
