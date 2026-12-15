#region

using System.Linq;
using UnityEditor;
using UnityEditor.Build;

#endregion

namespace LogitechG29.Editor
{




    [InitializeOnLoad]
    public class Inputter : UnityEditor.Editor
    {



        static Inputter()
        {
            var buildTargetGroup = EditorUserBuildSettings.selectedBuildTargetGroup;
            var fromBuildTargetGroup = NamedBuildTarget.FromBuildTargetGroup(buildTargetGroup);

            var definesString = PlayerSettings.GetScriptingDefineSymbols(fromBuildTargetGroup);

            var allDefines = definesString.Split(';').ToList();

            allDefines.AddRange(Symbols.Except(allDefines));

            PlayerSettings.SetScriptingDefineSymbols(fromBuildTargetGroup, string.Join(";", allDefines.ToArray()));
        }




        public static readonly string[] Symbols =
        {
            "INPUTTER"
        };
    }
}