using Keepers.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Keepers.Game
{
    /// <summary>
    /// Точка входа: нажми Play в любой сцене (даже пустой) — игра соберёт себя из кода.
    /// Данные берутся из Resources/Data/game-data.json (тот же DATA, что в браузерном прототипе).
    /// </summary>
    public static class GameBoot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindFirstObjectByType<BattleView>() != null) return;
            Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text);
            Application.targetFrameRate = 60;
            if (Object.FindFirstObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.08f, 0.07f, 0.06f);
            }
            new GameObject("Game", typeof(Sfx), typeof(BattleView));
        }
    }
}
