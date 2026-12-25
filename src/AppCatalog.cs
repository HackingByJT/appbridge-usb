using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace AppBridgeUsb
{
    internal sealed class InstalledApp
    {
        internal string Name { get; set; }
        internal string Package { get; set; }
        internal bool IsSystem { get; set; }
        internal bool HasName { get { return !String.Equals(Name, Package, StringComparison.Ordinal); } }

        public override string ToString() { return HasName ? Name + " (" + Package + ")" : Package; }
    }

    internal static class AppCatalog
    {
        private const int NameColumn = 30;

        // Reads "scrcpy --list-apps": " - Name<spaces up to 30> package", with " * " for system apps.
        // A name of 30 characters or more puts its package alone on the next line.
        internal static List<InstalledApp> Parse(string output)
        {
            List<InstalledApp> apps = new List<InstalledApp>();
            InstalledApp pending = null;
            foreach (string line in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                bool system = line.StartsWith(" * ", StringComparison.Ordinal);
                if (system || line.StartsWith(" - ", StringComparison.Ordinal))
                {
                    string entry = line.Substring(3);
                    pending = new InstalledApp { Name = entry.Trim(), IsSystem = system };
                    if (entry.Length <= NameColumn + 1 || entry[NameColumn - 1] != ' ' || entry[NameColumn] != ' ') continue;
                    string package = entry.Substring(NameColumn + 1);
                    if (!AdbService.IsPackageName(package)) continue;
                    pending.Name = entry.Substring(0, NameColumn).Trim();
                    pending.Package = package;
                }
                else if (pending != null && AdbService.IsPackageName(line.Trim())) pending.Package = line.Trim();
                else continue;
                if (pending.Name.Length == 0) pending.Name = pending.Package;
                apps.Add(pending);
                pending = null;
            }
            return Sort(apps);
        }

        internal static List<InstalledApp> Sort(IEnumerable<InstalledApp> apps)
        {
            return apps.OrderBy(app => app.IsSystem).ThenBy(app => app.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(app => app.Package, StringComparer.Ordinal).ToList();
        }

        // Best match first: the exact package, then names that start with the text, contain it, or only the package does.
        internal static List<InstalledApp> Find(List<InstalledApp> apps, string text)
        {
            if (text.Length == 0) return apps;
            return apps.Select(app => new { App = app, Rank = Rank(app, text) })
                .Where(match => match.Rank < 4).OrderBy(match => match.Rank).Select(match => match.App).ToList();
        }

        private static int Rank(InstalledApp app, string text)
        {
            if (String.Equals(app.Package, text, StringComparison.OrdinalIgnoreCase)) return 0;
            int position = Position(app.Name, text);
            return position == 0 ? 1 : position > 0 ? 2 : Position(app.Package, text) >= 0 ? 3 : 4;
        }

        private static int Position(string value, string text)
        {
            return CultureInfo.InvariantCulture.CompareInfo.IndexOf(value, text, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);
        }
    }
}
