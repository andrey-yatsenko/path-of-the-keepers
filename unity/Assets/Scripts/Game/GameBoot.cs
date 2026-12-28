using Keepers.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Keepers.Game
{
    /// <summary>
    /// Точка входа: нажми Play в любой сцене (даже пустой) — игра соберёт себя из кода.
    /// Данные берутся из Resources/Data/game-data.json.
    /// </summary>
    public static class GameBoot
    {
        /// <summary>Темп всех анимаций: 1.15 — на 15% быстрее. Время на чтение текста умножаем на него, чтобы оно не сокращалось.</summary>
        public const float AnimSpeed = 1.15f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Object.FindAnyObjectByType<BattleView>() != null) return;
            Time.timeScale = AnimSpeed;
            LoadTexts();
#if !UNITY_WEBGL || UNITY_EDITOR
            new GameObject("Pace", typeof(Pace)); // в браузере частоту задаёт сама страница
#endif
            if (Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera"; cam.orthographic = true; cam.allowHDR = cam.allowMSAA = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.08f, 0.07f, 0.06f);
            }
            // Без AudioListener все звуки идут с нулевой громкостью (в пустой сцене сборки его нет).
            if (Object.FindAnyObjectByType<AudioListener>() == null) Camera.main.gameObject.AddComponent<AudioListener>();
            new GameObject("Music", typeof(Music)); // отдельно от игры: при смене языка экран собирается заново, а музыка не прерывается
            new GameObject("Game", typeof(Sfx), typeof(BattleView));
        }

        const string LangKey = "keepers.lang";

        /// <summary>Таблица текстов (Resources/Localization/strings.csv) и данные игры на выбранном языке. Пока игрок не выбрал сам, берём язык телефона.</summary>
        static void LoadTexts()
        {
            var csv = Resources.Load<TextAsset>("Localization/strings");
            if (csv != null) Loc.Load(csv.text);
            Loc.SetLang(PlayerPrefs.GetString(LangKey, PhoneLanguage()));
            Db.D = GameData.FromJson(Resources.Load<TextAsset>("Data/game-data").text);
        }

        /// <summary>Язык телефона, если на него есть перевод, иначе английский.</summary>
        static string PhoneLanguage()
        {
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Russian: return "ru";
                case SystemLanguage.Ukrainian: return "uk";
                default: return Loc.Default;
            }
        }

        /// <summary>Меняет язык. Экран собирается заново, текущий бой продолжается с того же места.</summary>
        public static void SetLanguage(string code)
        {
            if (code == Loc.Lang || !Loc.Langs.Contains(code)) return;
            PlayerPrefs.SetString(LangKey, code); PlayerPrefs.Save();
            var game = Object.FindAnyObjectByType<BattleView>();
            if (game != null) { game.Handover(); Object.Destroy(game.gameObject); }
            LoadTexts();
            new GameObject("Game", typeof(Sfx), typeof(BattleView));
        }
    }
}
