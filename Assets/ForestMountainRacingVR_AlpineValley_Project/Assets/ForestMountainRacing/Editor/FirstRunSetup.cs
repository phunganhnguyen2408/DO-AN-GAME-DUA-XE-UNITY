#if UNITY_EDITOR
using UnityEditor;

namespace ForestMountainRacing.Editor
{
    [InitializeOnLoad]
    public static class FirstRunSetup
    {
        private const string Key = "ForestMountainRacing.AlpineScenePrompted.v1";

        static FirstRunSetup()
        {
            EditorApplication.delayCall += ShowPrompt;
        }

        private static void ShowPrompt()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (EditorPrefs.GetBool(Key, false)) return;
            EditorPrefs.SetBool(Key, true);
            bool build = EditorUtility.DisplayDialog(
                "Forest Mountain Racing – Alpine Valley",
                "Đã mở project Alpine Valley. Bạn có muốn Unity tự tạo Scene đường đua theo ảnh tham chiếu ngay bây giờ không?\n\nScene mới được lưu riêng, không ghi đè Scene cũ.",
                "Tạo Scene ngay", "Để sau");
            if (build) RacingCircuitBuilder.BuildFromFirstRun();
        }
    }
}
#endif
