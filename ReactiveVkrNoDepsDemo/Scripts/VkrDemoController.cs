using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ReactiveVkrNoDepsDemo
{
    public enum DemoMode
    {
        Traditional,
        Reactive
    }

    public sealed class VkrDemoController : MonoBehaviour
    {
        [Header("Scene references")]
        public Transform playerVisual;
        public Camera sceneCamera;
        public GameObject bonusObject;
        public GameObject damageZoneObject;
        public Transform groundTransform;
        public Transform decorativeBlock;

        [Header("Movement")]
        public float moveSpeed = 6f;
        public float jumpForce = 8.2f;
        public float gravity = 22f;
        public float groundY = 1f;
        public float leftLimit = -10f;
        public float rightLimit = 10f;

        [Header("Mode")]
        public DemoMode mode = DemoMode.Traditional;

        private readonly PlayerModel _model = new PlayerModel();
        private readonly List<string> _logs = new List<string>();
        private CompositeDisposable _reactiveBindings = new CompositeDisposable();
        private readonly SimpleSubject<float> _moveStream = new SimpleSubject<float>();
        private readonly SimpleSubject<Unit> _jumpStream = new SimpleSubject<Unit>();
        private readonly SimpleSubject<Unit> _pauseStream = new SimpleSubject<Unit>();
        private readonly SimpleSubject<int> _bonusStream = new SimpleSubject<int>();
        private readonly SimpleSubject<int> _damageStream = new SimpleSubject<int>();

        private float _horizontalInput;
        private float _verticalVelocity;
        private bool _isPaused;
        private bool _logToFile = true;
        private string _logFilePath;

        private int _uiHp;
        private int _uiScore;
        private int _uiStamina;
        private string _uiState;

        private int _rxUiHp;
        private int _rxUiScore;
        private int _rxUiStamina;
        private string _rxUiState;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;
        private GUIStyle _badgeStyle;
        private GUIStyle _buttonStyle;
        private Texture2D _whiteTex;

        private void Start()
        {
            EnsureReferences();
            BuildGuiStyles();
            InitLogFile();
            ResetScenario();
            ApplyMode(mode);
        }

        private void OnDestroy()
        {
            _reactiveBindings.Dispose();
        }

        private void Update()
        {
            AnimateWorld();
            HandleHotkeys();

            if (_isPaused)
            {
                UpdateCamera();
                return;
            }

            var rawX = Input.GetAxisRaw("Horizontal");
            if (Mathf.Abs(rawX) > 0.01f)
            {
                if (mode == DemoMode.Reactive)
                {
                    _moveStream.Publish(rawX);
                    Log($"Reactive: публикация события MOVE({rawX:0})");
                }
                else
                {
                    TraditionalMove(rawX);
                }
            }
            else
            {
                _horizontalInput = 0f;
                if (_model.IsGrounded.Value)
                {
                    if (mode == DemoMode.Reactive)
                    {
                        _model.StateName.Value = "Idle";
                    }
                    else
                    {
                        SetStateTraditional("Idle");
                        RefreshTraditionalHud();
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                if (mode == DemoMode.Reactive)
                {
                    _jumpStream.Publish(Unit.Default);
                    Log("Reactive: публикация события JUMP");
                }
                else
                {
                    TraditionalJump();
                }
            }

            ApplyGravityAndVerticalMovement();
            UpdateCamera();
        }

        public void HandleWorldTrigger(VkrTriggerZone zone)
        {
            if (zone == null || _isPaused) return;

            if (mode == DemoMode.Reactive)
            {
                if (zone.Kind == TriggerKind.Bonus)
                {
                    _bonusStream.Publish(zone.Value);
                    Log($"Reactive: публикация события BONUS(+{zone.Value})");
                }
                else
                {
                    _damageStream.Publish(zone.Value);
                    Log($"Reactive: публикация события DAMAGE(-{zone.Value})");
                }
            }
            else
            {
                if (zone.Kind == TriggerKind.Bonus)
                {
                    TraditionalAddScore(zone.Value);
                }
                else
                {
                    TraditionalTakeDamage(zone.Value);
                }
            }
        }

        private void HandleHotkeys()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1)) ApplyMode(DemoMode.Traditional);
            if (Input.GetKeyDown(KeyCode.Alpha2)) ApplyMode(DemoMode.Reactive);
            if (Input.GetKeyDown(KeyCode.R))
            {
                ResetScenario();
                Log("Сброс сцены.");
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (mode == DemoMode.Reactive)
                {
                    _pauseStream.Publish(Unit.Default);
                }
                else
                {
                    TogglePauseTraditional();
                }
            }
        }

        private void ApplyMode(DemoMode newMode)
        {
            mode = newMode;
            _reactiveBindings.Dispose();
            _reactiveBindings = new CompositeDisposable();

            if (mode == DemoMode.Reactive)
            {
                BindReactiveMode();
                _rxUiHp = _model.HP.Value;
                _rxUiScore = _model.Score.Value;
                _rxUiStamina = _model.Stamina.Value;
                _rxUiState = _model.StateName.Value;
                Log("Переключение в REACTIVE режим.");
            }
            else
            {
                SyncTraditionalHudFromModel();
                Log("Переключение в TRADITIONAL режим.");
            }
        }

        private void BindReactiveMode()
        {
            _moveStream.Subscribe(value =>
            {
                ApplyHorizontalMotion(value);
                _model.StateName.Value = "Run";
                Log($"Reactive subscriber: применено MOVE({value:0})");
            }).AddTo(_reactiveBindings);

            _jumpStream.Subscribe(_ =>
            {
                if (!_model.IsGrounded.Value)
                {
                    Log("Reactive subscriber: прыжок отклонен, персонаж не на земле.");
                    return;
                }

                _verticalVelocity = jumpForce;
                _model.IsGrounded.Value = false;
                _model.StateName.Value = "Jump";
                Log("Reactive subscriber: применен JUMP");
            }).AddTo(_reactiveBindings);

            _pauseStream.Subscribe(_ =>
            {
                _isPaused = !_isPaused;
                _model.StateName.Value = _isPaused ? "Pause" : "Idle";
                Log(_isPaused ? "Reactive subscriber: пауза включена." : "Reactive subscriber: пауза выключена.");
            }).AddTo(_reactiveBindings);

            _bonusStream.Subscribe(value =>
            {
                _model.Score.Value += value;
                Log($"Reactive subscriber: Score +={value}");
            }).AddTo(_reactiveBindings);

            _damageStream.Subscribe(value =>
            {
                _model.HP.Value = Mathf.Max(0, _model.HP.Value - value);
                Log($"Reactive subscriber: HP -={value}");
            }).AddTo(_reactiveBindings);

            _model.HP.Subscribe(value => _rxUiHp = value).AddTo(_reactiveBindings);
            _model.Score.Subscribe(value => _rxUiScore = value).AddTo(_reactiveBindings);
            _model.Stamina.Subscribe(value => _rxUiStamina = value).AddTo(_reactiveBindings);
            _model.StateName.Subscribe(value => _rxUiState = value).AddTo(_reactiveBindings);
        }

        private void TraditionalMove(float axis)
        {
            Log($"Traditional: Update() -> MOVE({axis:0}) -> manual HUD update");
            ApplyHorizontalMotion(axis);
            SetStateTraditional("Run");
            RefreshTraditionalHud();
        }

        private void TraditionalJump()
        {
            if (!_model.IsGrounded.Value)
            {
                Log("Traditional: Jump отклонен, персонаж не на земле.");
                return;
            }

            Log("Traditional: Update() -> JUMP -> manual HUD update");
            _verticalVelocity = jumpForce;
            _model.IsGrounded.Value = false;
            SetStateTraditional("Jump");
            RefreshTraditionalHud();
        }

        private void TraditionalAddScore(int value)
        {
            Log($"Traditional: OnTriggerEnter() -> Score +={value} -> updateHud()");
            _model.Score.Value += value;
            RefreshTraditionalHud();
        }

        private void TraditionalTakeDamage(int value)
        {
            Log($"Traditional: OnTriggerEnter() -> HP -={value} -> updateHud()");
            _model.HP.Value = Mathf.Max(0, _model.HP.Value - value);
            RefreshTraditionalHud();
        }

        private void TogglePauseTraditional()
        {
            _isPaused = !_isPaused;
            SetStateTraditional(_isPaused ? "Pause" : "Idle");
            Log(_isPaused ? "Traditional: включена пауза." : "Traditional: выключена пауза.");
            RefreshTraditionalHud();
        }

        private void ApplyHorizontalMotion(float axis)
        {
            _horizontalInput = axis;
            if (playerVisual == null) return;

            var pos = playerVisual.position;
            pos.x += axis * moveSpeed * Time.deltaTime;
            pos.x = Mathf.Clamp(pos.x, leftLimit, rightLimit);
            playerVisual.position = pos;

            if (Mathf.Abs(axis) > 0.01f)
            {
                playerVisual.localScale = new Vector3(Mathf.Sign(axis), 1f, 1f);
            }
        }

        private void ApplyGravityAndVerticalMovement()
        {
            if (playerVisual == null) return;

            var pos = playerVisual.position;
            _verticalVelocity -= gravity * Time.deltaTime;
            pos.y += _verticalVelocity * Time.deltaTime;

            if (pos.y <= groundY)
            {
                pos.y = groundY;
                _verticalVelocity = 0f;
                if (!_model.IsGrounded.Value)
                {
                    _model.IsGrounded.Value = true;
                    if (mode == DemoMode.Reactive)
                    {
                        _model.StateName.Value = Mathf.Abs(_horizontalInput) > 0.01f ? "Run" : "Idle";
                    }
                    else if (!_isPaused)
                    {
                        SetStateTraditional(Mathf.Abs(_horizontalInput) > 0.01f ? "Run" : "Idle");
                        RefreshTraditionalHud();
                    }
                }
            }

            playerVisual.position = pos;
        }

        private void AnimateWorld()
        {
            if (bonusObject != null && bonusObject.activeSelf)
            {
                bonusObject.transform.Rotate(0f, 160f * Time.deltaTime, 0f, Space.World);
                var p = bonusObject.transform.position;
                p.y = 1.8f + Mathf.Sin(Time.time * 3f) * 0.15f;
                bonusObject.transform.position = p;
            }

            if (decorativeBlock != null)
            {
                var p = decorativeBlock.position;
                decorativeBlock.position = new Vector3(p.x, 2.5f + Mathf.Sin(Time.time * 1.2f) * 0.06f, p.z);
            }
        }

        private void ResetScenario()
        {
            _model.Reset();
            _logs.Clear();
            _isPaused = false;
            _horizontalInput = 0f;
            _verticalVelocity = 0f;

            if (playerVisual != null)
            {
                playerVisual.position = new Vector3(-9f, groundY, 0f);
                playerVisual.localScale = Vector3.one;
            }

            if (bonusObject != null)
            {
                bonusObject.SetActive(true);
                bonusObject.transform.position = new Vector3(-1f, 1.8f, 0f);
            }

            if (damageZoneObject != null)
            {
                damageZoneObject.SetActive(true);
                damageZoneObject.transform.position = new Vector3(5.2f, 0.3f, 0f);
            }

            if (decorativeBlock != null)
            {
                decorativeBlock.position = new Vector3(8.5f, 2.5f, 0f);
            }

            SyncTraditionalHudFromModel();
            _rxUiHp = _model.HP.Value;
            _rxUiScore = _model.Score.Value;
            _rxUiStamina = _model.Stamina.Value;
            _rxUiState = _model.StateName.Value;
            Log("Сцена и журнал сброшены.");
        }

        private void SyncTraditionalHudFromModel()
        {
            _uiHp = _model.HP.Value;
            _uiScore = _model.Score.Value;
            _uiStamina = _model.Stamina.Value;
            _uiState = _model.StateName.Value;
        }

        private void RefreshTraditionalHud()
        {
            _uiHp = _model.HP.Value;
            _uiScore = _model.Score.Value;
            _uiStamina = _model.Stamina.Value;
            _uiState = _model.StateName.Value;
        }

        private void SetStateTraditional(string state)
        {
            _model.StateName.Value = state;
            _uiState = state;
        }

        private void UpdateCamera()
        {
            if (sceneCamera == null || playerVisual == null) return;
            sceneCamera.transform.position = new Vector3(Mathf.Clamp(playerVisual.position.x, -2f, 2f), 2.6f, -10f);
            sceneCamera.transform.rotation = Quaternion.identity;
        }

        private void EnsureReferences()
        {
            if (playerVisual == null)
            {
                var found = GameObject.FindWithTag("Player");
                if (found != null) playerVisual = found.transform;
            }

            if (sceneCamera == null)
            {
                sceneCamera = Camera.main;
            }
        }

        private void InitLogFile()
        {
            _logFilePath = Path.Combine(Application.persistentDataPath, "vkr_demo_log.txt");
            try
            {
                File.WriteAllText(_logFilePath, "VKR demo log\n");
            }
            catch (Exception ex)
            {
                _logToFile = false;
                Debug.LogWarning("Не удалось создать файл лога: " + ex.Message);
            }
        }

        private void BuildGuiStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = Texture2D.whiteTexture;
            }

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 14,
                wordWrap = true,
                padding = new RectOffset(14, 14, 12, 12)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            _textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13,
                wordWrap = true,
                normal = { textColor = Color.white }
            };

            _badgeStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 14,
                fixedHeight = 34
            };
        }

        private void Log(string message)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {message}";
            _logs.Insert(0, line);
            if (_logs.Count > 16) _logs.RemoveAt(_logs.Count - 1);
            Debug.Log(line);

            if (_logToFile)
            {
                try
                {
                    File.AppendAllText(_logFilePath, line + Environment.NewLine);
                }
                catch (Exception ex)
                {
                    _logToFile = false;
                    Debug.LogWarning("Не удалось записать лог в файл: " + ex.Message);
                }
            }
        }

        private void OnGUI()
        {
            if (_panelStyle == null) BuildGuiStyles();

            DrawBackgroundPanels();
            DrawTopPanel();
            DrawHudPanel();
            DrawExplanationPanel();
            DrawLogPanel();
        }

        private void DrawBackgroundPanels()
        {
            DrawRect(new Rect(12, 10, 720, 100), new Color(0.05f, 0.09f, 0.17f, 0.92f));
            DrawRect(new Rect(744, 10, 196, 40), mode == DemoMode.Reactive ? new Color(0.15f, 0.55f, 0.25f, 0.95f) : new Color(0.55f, 0.2f, 0.2f, 0.95f));
            DrawRect(new Rect(12, 120, 250, 250), new Color(0.05f, 0.09f, 0.17f, 0.90f));
            DrawRect(new Rect(274, 120, 310, 250), new Color(0.05f, 0.09f, 0.17f, 0.90f));
            DrawRect(new Rect(596, 120, 420, 360), new Color(0.05f, 0.09f, 0.17f, 0.90f));
        }

        private void DrawTopPanel()
        {
            GUI.Label(new Rect(24, 18, 520, 24), "Демонстрационный модуль ВКР: платформер с двумя подходами", _titleStyle);
            GUI.Label(new Rect(24, 46, 600, 22), "A/D или стрелки - движение, Space - прыжок, Esc - пауза, R - сброс", _textStyle);
            GUI.Label(new Rect(24, 68, 600, 22), "Логи видны в журнале справа, в Unity Console и в файле vkr_demo_log.txt", _textStyle);
            GUI.Box(new Rect(744, 10, 196, 40), mode == DemoMode.Reactive ? "REACTIVE" : "TRADITIONAL", _badgeStyle);

            if (GUI.Button(new Rect(748, 58, 92, 34), "1 - Classic", _buttonStyle)) ApplyMode(DemoMode.Traditional);
            if (GUI.Button(new Rect(844, 58, 92, 34), "2 - Rx", _buttonStyle)) ApplyMode(DemoMode.Reactive);
            if (GUI.Button(new Rect(940, 58, 92, 34), "R - Reset", _buttonStyle)) ResetScenario();
        }

        private void DrawHudPanel()
        {
            GUI.Label(new Rect(24, 132, 120, 22), "HUD", _titleStyle);

            int hp = mode == DemoMode.Reactive ? _rxUiHp : _uiHp;
            int score = mode == DemoMode.Reactive ? _rxUiScore : _uiScore;
            int stamina = mode == DemoMode.Reactive ? _rxUiStamina : _uiStamina;
            string state = mode == DemoMode.Reactive ? _rxUiState : _uiState;

            GUI.Label(new Rect(24, 164, 100, 18), "HP", _textStyle);
            DrawMeter(new Rect(24, 184, 210, 18), hp / 100f, new Color(0.85f, 0.24f, 0.24f));
            GUI.Label(new Rect(24, 208, 100, 18), $"{hp} / 100", _textStyle);

            GUI.Label(new Rect(24, 238, 100, 18), "Stamina", _textStyle);
            DrawMeter(new Rect(24, 258, 210, 18), stamina / 100f, new Color(0.26f, 0.62f, 0.93f));
            GUI.Label(new Rect(24, 282, 120, 18), $"{stamina} / 100", _textStyle);

            GUI.Label(new Rect(24, 314, 200, 18), $"Score: {score}", _textStyle);
            GUI.Label(new Rect(24, 336, 200, 18), $"State: {state}", _textStyle);
            GUI.Label(new Rect(24, 358, 220, 18), _isPaused ? "Пауза активна" : "Игра активна", _textStyle);
        }

        private void DrawExplanationPanel()
        {
            GUI.Label(new Rect(286, 132, 260, 22), "Как читать различие подходов", _titleStyle);

            string explanation = mode == DemoMode.Reactive
                ? "Reactive: нажатия сначала публикуются как события. Подписчики меняют модель игрока. HUD обновляется автоматически через ReactiveProperty. В журнале видно две стадии: публикация события и обработка subscriber'ом."
                : "Traditional: контроллер в Update() сам обрабатывает ввод, меняет модель и вручную обновляет HUD. В журнале видны строки Update() и updateHud(), то есть логика и интерфейс связаны напрямую.";

            GUI.Label(new Rect(286, 164, 274, 120), explanation, _textStyle);
            GUI.Label(new Rect(286, 300, 274, 18), "Файл лога:", _textStyle);
            GUI.Label(new Rect(286, 320, 274, 44), _logFilePath, _textStyle);
        }

        private void DrawLogPanel()
        {
            GUI.Label(new Rect(608, 132, 220, 22), "Журнал событий", _titleStyle);
            for (int i = 0; i < _logs.Count; i++)
            {
                GUI.Label(new Rect(608, 164 + i * 18, 390, 18), _logs[i], _textStyle);
            }
        }

        private void DrawMeter(Rect rect, float value, Color fillColor)
        {
            value = Mathf.Clamp01(value);
            DrawRect(rect, new Color(0.15f, 0.18f, 0.24f, 1f));
            DrawRect(new Rect(rect.x + 2, rect.y + 2, (rect.width - 4) * value, rect.height - 4), fillColor);
        }

        private void DrawRect(Rect rect, Color color)
        {
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, _whiteTex);
            GUI.color = old;
        }
    }

    internal static class DisposableExtensions
    {
        public static void AddTo(this IDisposable disposable, CompositeDisposable bag)
        {
            bag.Add(disposable);
        }
    }
}
