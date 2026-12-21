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
            if (Object.FindAnyObjectByType<BattleView>() != null) return;
            LoadTexts();
#if !UNITY_WEBGL || UNITY_EDITOR
            Application.targetFrameRate = 60; // в браузере частоту задаёт сама страница
#endif
            if (Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera"; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.08f, 0.07f, 0.06f);
            }
            new GameObject("Game", typeof(Sfx), typeof(BattleView));
        }

        const string LangKey = "keepers.lang";

        /// <summary>Таблица текстов (Resources/Localization/strings.csv) и данные игры на выбранном языке. По умолчанию английский.</summary>
        static void LoadTexts()
        {
            var csv = Resources.Load<TextAsset>("Localization/strings");
            if (csv != null) Loc.Load(csv.text);
            Loc.SetLang(PlayerPrefs.GetString(LangKey, Loc.Default));
            Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text);
        }

        /// <summary>Следующий язык из таблицы. Экран собирается заново, текущий бой начинается сначала.</summary>
        public static void NextLanguage()
        {
            if (Loc.Langs.Count == 0) return;
            int i = Loc.Langs.IndexOf(Loc.Lang);
            PlayerPrefs.SetString(LangKey, Loc.Langs[(i + 1) % Loc.Langs.Count]); PlayerPrefs.Save();
            var game = Object.FindAnyObjectByType<BattleView>();
            if (game != null) Object.Destroy(game.gameObject);
            LoadTexts();
            new GameObject("Game", typeof(Sfx), typeof(BattleView));
        }
    }
}
