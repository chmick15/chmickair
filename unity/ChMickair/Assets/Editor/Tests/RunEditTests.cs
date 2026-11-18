using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

// Lance les tests NUnit de l'assemblage ChMickair.Tests.Editor en mode batch, de façon synchrone.
// (tools/unity_batch.sh ajoute -quit, qui coupe `-runTests` avant la fin ; ici l'éditeur ne quitte
// qu'après les tests.) Résultats dans $TEST_OUT (défaut : Library/chmickair_tests.txt), code de sortie 0 si tout passe.
//   tools/unity_batch.sh -executeMethod ChMickair.EditorTools.RunEditTests.Run
namespace ChMickair.EditorTools
{
    public static class RunEditTests
    {
        const string AssemblyName = "ChMickair.Tests.Editor";

        public static void Run()
        {
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == AssemblyName);
            if (asm == null)
            {
                Debug.LogError("[Ch'Mickair] Assemblage de tests introuvable : " + AssemblyName);
                EditorApplication.Exit(1);
                return;
            }
            int pass = 0, fail = 0;
            var report = new StringBuilder();
            foreach (var type in asm.GetTypes().OrderBy(t => t.FullName))
            {
                var tests = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                                .Where(m => m.GetCustomAttributes(true).Any(a => a.GetType().Name == "TestAttribute"))
                                .OrderBy(m => m.Name).ToArray();
                if (tests.Length == 0) continue;
                foreach (var m in tests)
                {
                    string name = type.Name + "." + m.Name;
                    try
                    {
                        m.Invoke(Activator.CreateInstance(type), null);
                        pass++;
                        report.AppendLine("PASS " + name);
                    }
                    catch (TargetInvocationException e)
                    {
                        fail++;
                        report.AppendLine("FAIL " + name + " : " + e.InnerException?.Message);
                    }
                }
            }
            string path = Environment.GetEnvironmentVariable("TEST_OUT") ?? Path.Combine(Application.dataPath, "../Library/chmickair_tests.txt");
            report.AppendLine($"TOTAL {pass} réussi(s), {fail} échec(s)");
            File.WriteAllText(path, report.ToString());
            Debug.Log($"[Ch'Mickair] Tests : {pass} réussi(s), {fail} échec(s) → {path}");
            EditorApplication.Exit(fail == 0 ? 0 : 1);
        }
    }
}
