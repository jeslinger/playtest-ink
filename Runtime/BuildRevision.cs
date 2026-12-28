#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace Eslinger.Playtest
{
    public sealed class BuildRevision : MonoBehaviour
    {
        public string commit;
        public static string Value { get; private set; }
        void Awake() { Value=commit; }
#if UNITY_EDITOR
        public static string Read()
        {
            try {
                using (var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("git","rev-parse HEAD"){
                    WorkingDirectory=System.IO.Path.GetDirectoryName(Application.dataPath),
                    UseShellExecute=false, RedirectStandardOutput=true, RedirectStandardError=true, CreateNoWindow=true }))
                {
                    if(p.WaitForExit(1500) && p.ExitCode==0) return p.StandardOutput.ReadToEnd().Trim();
                }
            } catch(System.Exception) {}
            return "";
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void EditorRevision() { if(Application.isEditor) Value=Read(); }
#endif
    }
}
#endif
