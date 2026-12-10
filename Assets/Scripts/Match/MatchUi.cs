using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class MatchUi : MonoBehaviour
{
    MatchBootstrap _match;
    Font _font;
    GameObject _startPanel;
    GameObject _endPanel;
    Text _title;
    Text _reason;
    Text _attack;
    Text _defense;
    Text _clock;
    Text _status;

    public void Build(MatchBootstrap match)
    {
        _match = match;
        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (FindObjectOfType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem");
            events.AddComponent<EventSystem>();
            events.AddComponent<StandaloneInputModule>();
        }

        var canvasObject = new GameObject("MatchCanvas");
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        canvasObject.AddComponent<GraphicRaycaster>();

        _attack = HudText(canvasObject.transform, "T 0", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -18f), new Vector2(280f, 36f), new Color(1f, 0.55f, 0.4f), TextAnchor.MiddleLeft);
        _defense = HudText(canvasObject.transform, "CT 0", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -18f), new Vector2(280f, 36f), new Color(0.55f, 0.78f, 1f), TextAnchor.MiddleRight);
        _clock = HudText(canvasObject.transform, "80", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(160f, 36f), Color.white, TextAnchor.MiddleCenter);
        _status = HudText(canvasObject.transform, string.Empty, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -52f), new Vector2(520f, 28f), new Color(1f, 0.9f, 0.7f), TextAnchor.MiddleCenter);
        _status.fontSize = 18;
        Text roam = HudText(canvasObject.transform, "右键转向   WASD 飞行   Q/E 升降   Shift 加速   滚轮改速度", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 16f), new Vector2(900f, 28f), new Color(1f, 1f, 1f, 0.75f), TextAnchor.MiddleCenter);
        roam.fontSize = 16;

        _startPanel = Panel(canvasObject.transform, new Color(0.05f, 0.06f, 0.08f, 0.82f));
        Label(_startPanel.transform, "战术对决", 42, new Vector2(0f, 70f), Color.white);
        Label(_startPanel.transform, "四名进攻方对四名防守方。突破、辅助、狙击、潜伏各司其职。", 20, new Vector2(0f, 18f), new Color(0.8f, 0.82f, 0.84f));
        Button(_startPanel.transform, "开始比赛", new Vector2(0f, -50f), () => _match.StartMatch());

        _endPanel = Panel(canvasObject.transform, new Color(0.05f, 0.06f, 0.08f, 0.78f));
        _title = Label(_endPanel.transform, "比赛结束", 40, new Vector2(0f, 70f), Color.white);
        _reason = Label(_endPanel.transform, string.Empty, 22, new Vector2(0f, 18f), new Color(0.85f, 0.85f, 0.85f));
        Button(_endPanel.transform, "再来一局", new Vector2(0f, -50f), () => _match.Restart());
        _endPanel.SetActive(false);
    }

    public void ShowIdle()
    {
        _startPanel.SetActive(true);
        _endPanel.SetActive(false);
        _status.text = "等待开始";
        _clock.text = "80";
        _attack.text = "进攻 4";
        _defense.text = "防守 4";
    }

    public void ShowLive()
    {
        _startPanel.SetActive(false);
        _endPanel.SetActive(false);
    }

    public void Tick()
    {
        _attack.text = "进攻 " + MatchWorld.AttackAlive;
        _defense.text = "防守 " + MatchWorld.DefenseAlive;
        if (MatchWorld.Planted)
        {
            _clock.text = MatchWorld.FuseLeft.ToString("0.0");
            _status.text = "炸弹已安装";
        }
        else if (MatchWorld.Live)
        {
            _clock.text = Mathf.CeilToInt(Mathf.Max(0f, MatchWorld.RoundTimeLeft)).ToString();
            _status.text = MatchWorld.AttackSite == LaneGraph.ASite ? "进攻方默认打 A 点" : "进攻方默认打 B 点";
        }

        if (!MatchWorld.Live && !string.IsNullOrEmpty(MatchWorld.Result))
        {
            _endPanel.SetActive(true);
            _title.text = MatchWorld.Result;
            _reason.text = MatchWorld.Reason;
            _status.text = MatchWorld.Reason;
        }
    }

    GameObject Panel(Transform parent, Color color)
    {
        var panel = new GameObject("Panel");
        panel.transform.SetParent(parent, false);
        var image = panel.AddComponent<Image>();
        image.color = color;
        var rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return panel;
    }

    Text Label(Transform parent, string text, int size, Vector2 position, Color color)
    {
        var item = new GameObject("Label");
        item.transform.SetParent(parent, false);
        var label = item.AddComponent<Text>();
        label.font = _font;
        label.text = text;
        label.fontSize = size;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = color;
        var rect = label.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(900f, 60f);
        return label;
    }

    Text HudText(Transform parent, string text, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color, TextAnchor anchor)
    {
        var item = new GameObject("Hud");
        item.transform.SetParent(parent, false);
        var label = item.AddComponent<Text>();
        label.font = _font;
        label.text = text;
        label.fontSize = 26;
        label.alignment = anchor;
        label.color = color;
        var rect = label.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return label;
    }

    void Button(Transform parent, string caption, Vector2 position, UnityEngine.Events.UnityAction action)
    {
        var item = new GameObject(caption);
        item.transform.SetParent(parent, false);
        var image = item.AddComponent<Image>();
        image.color = new Color(0.85f, 0.45f, 0.16f, 1f);
        var button = item.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);
        var rect = item.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(220f, 52f);
        var label = Label(item.transform, caption, 24, Vector2.zero, Color.white);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = Vector2.zero;
    }
}
