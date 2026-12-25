using System;
using System.IO;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using BepInEx;
using BepInEx.Configuration;
using AgonyMotion;

// Run against BepInEx and the actual F12 entry constructor, without Unity scene objects.
static class SettingsCheck
{
    static readonly BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static void Main(string[] args)
    {
        typeof(Paths).GetProperty("BepInExConfigPath").SetValue(null, Path.GetFullPath("core-test.cfg"), null);
        var original = new Dictionary<string,string>();
        if (File.Exists(args[1]))
        {
            string section="";
            foreach (var raw in File.ReadAllLines(args[1]))
            {
                string line=raw.Trim();
                if (line.StartsWith("[")) section=line.Trim('[',']');
                int divider=line.IndexOf('=');
                if (divider>0 && !line.StartsWith("#"))
                    original[section+"/"+line.Substring(0,divider).Trim()] = line.Substring(divider+1).Trim();
            }
        }
        var cm = Assembly.LoadFrom(args[0]).GetType("ConfigurationManager.ConfigSettingEntry", true);
        var file = new ConfigFile(Path.GetFullPath(args[1]), false);
        file.SaveOnConfigSet = false;
        var plugin = (Plugin)FormatterServices.GetUninitializedObject(typeof(Plugin));
        typeof(BaseUnityPlugin).GetField("<Config>k__BackingField", Private).SetValue(plugin, file);
        typeof(Plugin).GetMethod("BindSettings", Private).Invoke(plugin, null);
        var language = (ConfigEntry<Plugin.Language>)file["Interface", "Language / Язык"];
        // No Unity player loop in this test. Simulate rebuilding the displayed list.
        var callback = (EventHandler)Delegate.CreateDelegate(typeof(EventHandler),plugin,
            typeof(Plugin).GetMethod("LanguageChanged", Private));
        language.SettingChanged -= callback;
        foreach (var lang in new[]{Plugin.Language.Русский,Plugin.Language.English,Plugin.Language.Русский})
        {
            language.Value = lang;
            int n=0;
            foreach (var pair in file)
            {
                var entry = pair.Value;
                if (entry == language) continue;
                var row = Activator.CreateInstance(cm,BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,new object[]{entry,null},null);
                var value=(string)cm.GetProperty("Description").GetValue(row,null);
                if (String.IsNullOrEmpty(value) || Array.Exists(value.ToCharArray(),c=>c>='А' && c<='я') != (lang==Plugin.Language.Русский))
                    throw new Exception(entry.Definition.Key+" tooltip mismatch: "+value);
                ++n;
            }
            if (n!=18) throw new Exception("Missing setting");
            Console.WriteLine("PASS ConfigurationManager: "+lang+", "+n+" descriptions");
        }
        int checkedValues=0;
        foreach (var pair in file)
        {
            if (pair.Value==language) continue;
            if (original.TryGetValue(pair.Key.Section+"/"+pair.Key.Key,out string before))
            {
                if (!String.Equals(pair.Value.GetSerializedValue(),before,StringComparison.OrdinalIgnoreCase))
                    throw new Exception("Value changed: "+pair.Key.Key);
                checkedValues++;
            }
        }
        if (original.Count>0) Console.WriteLine("PASS unchanged existing values: "+checkedValues);
        language.Value=Plugin.Language.English;
        file.Save();
        var reload = new ConfigFile(Path.GetFullPath(args[1]), false);
        reload.SaveOnConfigSet=false;
        if (reload.Bind("Interface","Language / Язык",Plugin.Language.Русский,"").Value!=Plugin.Language.English)
            throw new Exception("Language did not persist");
        Console.WriteLine("PASS saved language");
    }
}
