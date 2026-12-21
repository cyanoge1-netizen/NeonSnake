using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace NeonSnake
{
    public class SnakeGame : MonoBehaviour
    {
        private enum GameState
        {
            Title,
            Playing,
            Paused,
            GameOver
        }

        private struct BurstParticle
        {
            public Transform Transform;
            public Renderer Renderer;
            public Vector2 Velocity;
            public float Life;
            public float MaxLife;
            public Color Color;
        }

        private const string BestScoreKey = "NeonSnake_BestScore";
        private const string WrapWallsKey = "NeonSnake_WrapWalls";
        private const string MutedKey = "NeonSnake_Muted";

        [Header("Board Configuration")]
        [SerializeField] private int gridWidth = 18;
        [SerializeField] private int gridHeight = 24;
        [SerializeField] private float startSpeed = 6.2f;
        [SerializeField] private float maxSpeed = 14.5f;
        [SerializeField] private float speedPerFood = 0.22f;

        private GameState _state = GameState.Title;
        private SnakeAudio _audio;
        private Camera _cam;
        private Shader _neonShader;
        private Material _sharedMat;
        private MaterialPropertyBlock _mpb;

        private readonly List<Vector2Int> _snakeCells = new List<Vector2Int>();
        private readonly List<Vector2Int> _prevCells = new List<Vector2Int>();
        private readonly List<Transform> _segmentTransforms = new List<Transform>();
        private readonly List<Renderer> _segmentRenderers = new List<Renderer>();
        private readonly Queue<Vector2Int> _dirQueue = new Queue<Vector2Int>();
        private readonly List<BurstParticle> _particles = new List<BurstParticle>();

        private Transform _boardRoot;
        private Transform _snakeRoot;
        private Transform _fxRoot;
        private Transform _eyeLeft;
        private Transform _eyeRight;
        private Transform _foodTransform;
        private Renderer _foodRenderer;
        private Transform _bonusTransform;
        private Renderer _bonusRenderer;

        private Vector2Int _direction = Vector2Int.right;
        private Vector2Int _foodCell;
        private Vector2Int _bonusCell;
        private bool _hasBonus;
        private float _bonusTimer;
        private int _foodEatenCount;
        private int _comboStreak;
        private float _comboTimer;

        private float _tickTimer;
        private float _currentSpeed;
        private int _score;
        private int _bestScore;
        private bool _isNewBest;
        private bool _wrapWalls;
        private bool _muted;

        private Vector2 _swipeStart;
        private bool _swipeActive;
        private float _shakeTimer;
        private Vector3 _baseCamPos;
        private int _lastScreenW;
        private int _lastScreenH;

        // Colors
        private static readonly Color BgColor = new Color(0.03f, 0.045f, 0.09f, 1f);
        private static readonly Color TileDark = new Color(0.055f, 0.075f, 0.135f, 1f);
        private static readonly Color TileLight = new Color(0.072f, 0.098f, 0.17f, 1f);
        private static readonly Color BorderColor = new Color(0.0f, 0.85f, 1.0f, 1f);
        private static readonly Color BorderWrapColor = new Color(0.68f, 0.35f, 1.0f, 1f);
        private static readonly Color HeadColor = new Color(0.18f, 1.0f, 0.62f, 1f);
        private static readonly Color BodyColorStart = new Color(0.08f, 0.90f, 0.56f, 1f);
        private static readonly Color BodyColorEnd = new Color(0.02f, 0.45f, 0.55f, 1f);
        private static readonly Color FoodColor = new Color(1.0f, 0.22f, 0.56f, 1f);
        private static readonly Color BonusColor = new Color(1.0f, 0.82f, 0.14f, 1f);

        private readonly List<Renderer> _borderRenderers = new List<Renderer>();

        // UI Elements
        private Font _uiFont;
        private Text _scoreText;
        private Text _bestText;
        private Text _speedText;
        private Text _pauseBtnText;
        private Text _muteBtnText;
        private GameObject _titlePanel;
        private Text _titleBestText;
        private Text _wrapToggleText;
        private GameObject _pausePanel;
        private GameObject _gameOverPanel;
        private Text _gameOverScoreText;
        private Text _gameOverBestText;
        private Text _gameOverLenText;
        private GameObject _dpadPanel;

        private void Awake()
        {
            _bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
            _wrapWalls = PlayerPrefs.GetInt(WrapWallsKey, 0) == 1;
            _muted = PlayerPrefs.GetInt(MutedKey, 0) == 1;

            _audio = GetComponent<SnakeAudio>();
            if (_audio == null) _audio = gameObject.AddComponent<SnakeAudio>();
            _audio.Muted = _muted;

            _mpb = new MaterialPropertyBlock();
            _neonShader = Resources.Load<Shader>("NeonLit");
            if (_neonShader == null) _neonShader = Shader.Find("AGY/NeonLit");
            if (_neonShader == null) _neonShader = Shader.Find("Unlit/Color");
            if (_neonShader == null) _neonShader = Shader.Find("Sprites/Default");

            _sharedMat = new Material(_neonShader);
            _sharedMat.enableInstancing = true;

            _uiFont = LoadSafeFont();
            SetupCamera();
            EnsureEventSystem();
            BuildWorld();
            BuildUI();
            FitCameraToBoard();
            ResetSnake(false);
            ShowState(GameState.Title);
        }

        private void Update()
        {
            if (Screen.width != _lastScreenW || Screen.height != _lastScreenH)
                FitCameraToBoard();

            ReadInput();
            UpdateCameraShake();
            UpdateParticles();

            if (_state == GameState.Playing)
            {
                if (_comboTimer > 0f)
                {
                    _comboTimer -= Time.deltaTime;
                    if (_comboTimer <= 0f) _comboStreak = 0;
                }

                if (_hasBonus)
                {
                    _bonusTimer -= Time.deltaTime;
                    float pulse = 0.62f + Mathf.Sin(Time.time * 12f) * 0.14f;
                    if (_bonusTimer < 2.2f)
                        pulse *= (Mathf.Sin(Time.time * 24f) > 0f ? 1.05f : 0.45f);
                    _bonusTransform.localScale = new Vector3(pulse, pulse, 0.35f);
                    _bonusTransform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 90f);
                    if (_bonusTimer <= 0f)
                    {
                        _hasBonus = false;
                        _bonusTransform.gameObject.SetActive(false);
                    }
                }

                float stepDuration = 1f / Mathf.Max(1f, _currentSpeed);
                _tickTimer += Time.deltaTime;
                while (_tickTimer >= stepDuration)
                {
                    _tickTimer -= stepDuration;
                    StepSnake();
                    if (_state != GameState.Playing) break;
                }

                float lerpT = Mathf.Clamp01(_tickTimer / stepDuration);
                UpdateVisualPositions(lerpT);
            }

            if (_foodTransform != null && _foodTransform.gameObject.activeSelf)
            {
                float fp = 0.72f + Mathf.Sin(Time.time * 7.5f) * 0.08f;
                _foodTransform.localScale = new Vector3(fp, fp, 0.30f);
                _foodTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.5f) * 14f);
            }
        }

        private static Font LoadSafeFont()
        {
            Font f = null;
            try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
            if (f == null)
            {
                try { f = Resources.GetBuiltinResource<Font>("Arial.ttf"); } catch { }
            }
            if (f == null)
            {
                try { f = Font.CreateDynamicFontFromOSFont("sans-serif", 28); } catch { }
            }
            return f;
        }

        private void SetupCamera()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                _cam = go.AddComponent<Camera>();
            }
            _cam.orthographic = true;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = BgColor;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 50f;
            _cam.transform.rotation = Quaternion.identity;
        }

        private void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void FitCameraToBoard()
        {
            _lastScreenW = Screen.width;
            _lastScreenH = Screen.height;
            float aspect = Mathf.Max(0.35f, (float)Screen.width / Mathf.Max(1, Screen.height));
            bool isPortrait = aspect < 0.95f;

            float topHudUnits = isPortrait ? 2.4f : 1.9f;
            float bottomCtrlUnits = isPortrait ? 5.6f : 1.4f;
            float sideMargin = 1.6f;

            float neededHeight = gridHeight + topHudUnits + bottomCtrlUnits;
            float neededWidth = gridWidth + sideMargin * 2f;

            float orthoForHeight = neededHeight * 0.5f;
            float orthoForWidth = (neededWidth * 0.5f) / aspect;
            _cam.orthographicSize = Mathf.Max(orthoForHeight, orthoForWidth);

            // Shift camera slightly downward so board sits cleanly between top HUD and bottom D-pad
            float centerOffsetY = (topHudUnits - bottomCtrlUnits) * 0.5f;
            _baseCamPos = new Vector3(0f, -centerOffsetY, -12f);
            _cam.transform.position = _baseCamPos;
        }

        private void BuildWorld()
        {
            _boardRoot = new GameObject("Board").transform;
            _boardRoot.SetParent(transform, false);

            _snakeRoot = new GameObject("Snake").transform;
            _snakeRoot.SetParent(transform, false);

            _fxRoot = new GameObject("FX").transform;
            _fxRoot.SetParent(transform, false);

            // Checkerboard tiles
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    var tile = CreateBlock(_boardRoot, $"T_{x}_{y}", PrimitiveType.Quad);
                    tile.transform.localPosition = CellToWorld(new Vector2Int(x, y), 0.35f);
                    tile.transform.localScale = new Vector3(0.96f, 0.96f, 1f);
                    Color c = ((x + y) % 2 == 0) ? TileDark : TileLight;
                    ApplyColor(tile.GetComponent<Renderer>(), c, Color.black);
                }
            }

            // Neon border frame
            float hw = gridWidth * 0.5f;
            float hh = gridHeight * 0.5f;
            float thick = 0.22f;
            CreateBorderBar(new Vector3(0f, hh + thick * 0.5f, 0.05f), new Vector3(gridWidth + thick * 2f, thick, 0.25f));
            CreateBorderBar(new Vector3(0f, -hh - thick * 0.5f, 0.05f), new Vector3(gridWidth + thick * 2f, thick, 0.25f));
            CreateBorderBar(new Vector3(-hw - thick * 0.5f, 0f, 0.05f), new Vector3(thick, gridHeight, 0.25f));
            CreateBorderBar(new Vector3(hw + thick * 0.5f, 0f, 0.05f), new Vector3(thick, gridHeight, 0.25f));
            UpdateBorderStyle();

            // Food cube
            var foodGo = CreateBlock(_boardRoot, "Food", PrimitiveType.Cube);
            _foodTransform = foodGo.transform;
            _foodRenderer = foodGo.GetComponent<Renderer>();
            ApplyColor(_foodRenderer, FoodColor, FoodColor * 0.95f);

            // Bonus star cube
            var bonusGo = CreateBlock(_boardRoot, "Bonus", PrimitiveType.Cube);
            _bonusTransform = bonusGo.transform;
            _bonusRenderer = bonusGo.GetComponent<Renderer>();
            ApplyColor(_bonusRenderer, BonusColor, BonusColor * 1.1f);
            _bonusTransform.gameObject.SetActive(false);
        }

        private void CreateBorderBar(Vector3 pos, Vector3 scale)
        {
            var bar = CreateBlock(_boardRoot, "Border", PrimitiveType.Cube);
            bar.transform.localPosition = pos;
            bar.transform.localScale = scale;
            var r = bar.GetComponent<Renderer>();
            _borderRenderers.Add(r);
        }

        private void UpdateBorderStyle()
        {
            Color c = _wrapWalls ? BorderWrapColor : BorderColor;
            for (int i = 0; i < _borderRenderers.Count; i++)
                ApplyColor(_borderRenderers[i], c * 0.65f, c * 0.95f);
        }

        private GameObject CreateBlock(Transform parent, string name, PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = _sharedMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        private void ApplyColor(Renderer r, Color baseCol, Color emissionCol)
        {
            if (r == null) return;
            _mpb.Clear();
            _mpb.SetColor("_BaseColor", baseCol);
            _mpb.SetColor("_EmissionColor", emissionCol);
            _mpb.SetColor("_Color", baseCol);
            _mpb.SetFloat("_GridIntensity", 0f);
            r.SetPropertyBlock(_mpb);
        }

        private Vector3 CellToWorld(Vector2Int cell, float z = 0f)
        {
            float wx = cell.x - gridWidth * 0.5f + 0.5f;
            float wy = cell.y - gridHeight * 0.5f + 0.5f;
            return new Vector3(wx, wy, z);
        }

        private void ResetSnake(bool startPlaying)
        {
            for (int i = 0; i < _segmentTransforms.Count; i++)
            {
                if (_segmentTransforms[i] != null)
                    Destroy(_segmentTransforms[i].gameObject);
            }
            _segmentTransforms.Clear();
            _segmentRenderers.Clear();
            _snakeCells.Clear();
            _prevCells.Clear();
            _dirQueue.Clear();
            _eyeLeft = null;
            _eyeRight = null;

            _direction = Vector2Int.right;
            _score = 0;
            _isNewBest = false;
            _foodEatenCount = 0;
            _comboStreak = 0;
            _comboTimer = 0f;
            _tickTimer = 0f;
            _currentSpeed = startSpeed;
            _hasBonus = false;
            if (_bonusTransform != null) _bonusTransform.gameObject.SetActive(false);

            int cx = gridWidth / 2;
            int cy = gridHeight / 2;
            for (int i = 0; i < 4; i++)
            {
                var cell = new Vector2Int(cx - i, cy);
                _snakeCells.Add(cell);
                _prevCells.Add(cell);
                AddSegmentVisual(i);
            }

            UpdateEyes();
            UpdateSegmentColors();
            SpawnFood();
            UpdateVisualPositions(1f);
            UpdateHud();

            if (startPlaying)
                ShowState(GameState.Playing);
        }

        private void AddSegmentVisual(int index)
        {
            var go = CreateBlock(_snakeRoot, $"Seg_{index}", PrimitiveType.Cube);
            float scale = index == 0 ? 0.90f : Mathf.Lerp(0.84f, 0.66f, Mathf.Clamp01(index / 25f));
            go.transform.localScale = new Vector3(scale, scale, index == 0 ? 0.34f : 0.26f);
            _segmentTransforms.Add(go.transform);
            _segmentRenderers.Add(go.GetComponent<Renderer>());

            if (index == 0)
            {
                var left = CreateBlock(go.transform, "EyeL", PrimitiveType.Cube);
                left.transform.localScale = new Vector3(0.20f, 0.20f, 0.22f);
                ApplyColor(left.GetComponent<Renderer>(), new Color(0.02f, 0.05f, 0.08f), new Color(0.8f, 1f, 1f));
                _eyeLeft = left.transform;

                var right = CreateBlock(go.transform, "EyeR", PrimitiveType.Cube);
                right.transform.localScale = new Vector3(0.20f, 0.20f, 0.22f);
                ApplyColor(right.GetComponent<Renderer>(), new Color(0.02f, 0.05f, 0.08f), new Color(0.8f, 1f, 1f));
                _eyeRight = right.transform;
            }
        }

        private void UpdateSegmentColors()
        {
            int count = _segmentRenderers.Count;
            for (int i = 0; i < count; i++)
            {
                if (i == 0)
                {
                    ApplyColor(_segmentRenderers[i], HeadColor, HeadColor * 0.85f);
                }
                else
                {
                    float t = count > 1 ? (float)i / (count - 1) : 0f;
                    Color c = Color.Lerp(BodyColorStart, BodyColorEnd, t);
                    ApplyColor(_segmentRenderers[i], c, c * (0.55f - t * 0.25f));
                    float s = Mathf.Lerp(0.85f, 0.64f, t);
                    _segmentTransforms[i].localScale = new Vector3(s, s, 0.26f);
                }
            }
        }

        private void UpdateEyes()
        {
            if (_eyeLeft == null || _eyeRight == null) return;
            Vector2 fwd = new Vector2(_direction.x, _direction.y);
            Vector2 side = new Vector2(-fwd.y, fwd.x);
            Vector2 l = fwd * 0.24f + side * 0.20f;
            Vector2 r = fwd * 0.24f - side * 0.20f;
            _eyeLeft.localPosition = new Vector3(l.x, l.y, -0.52f);
            _eyeRight.localPosition = new Vector3(r.x, r.y, -0.52f);
        }

        private void StepSnake()
        {
            _prevCells.Clear();
            for (int i = 0; i < _snakeCells.Count; i++)
                _prevCells.Add(_snakeCells[i]);

            if (_dirQueue.Count > 0)
            {
                Vector2Int nextDir = _dirQueue.Dequeue();
                if (nextDir != -_direction)
                {
                    _direction = nextDir;
                    UpdateEyes();
                }
            }

            Vector2Int head = _snakeCells[0] + _direction;

            if (_wrapWalls)
            {
                if (head.x < 0) head.x = gridWidth - 1;
                else if (head.x >= gridWidth) head.x = 0;
                if (head.y < 0) head.y = gridHeight - 1;
                else if (head.y >= gridHeight) head.y = 0;
            }
            else
            {
                if (head.x < 0 || head.x >= gridWidth || head.y < 0 || head.y >= gridHeight)
                {
                    TriggerGameOver();
                    return;
                }
            }

            bool willEatFood = (head == _foodCell);
            bool willEatBonus = (_hasBonus && head == _bonusCell);

            // Check self-collision (tail moves away unless growing)
            int checkLimit = willEatFood ? _snakeCells.Count : _snakeCells.Count - 1;
            for (int i = 0; i < checkLimit; i++)
            {
                if (_snakeCells[i] == head)
                {
                    TriggerGameOver();
                    return;
                }
            }

            _snakeCells.Insert(0, head);

            if (willEatFood)
            {
                _foodEatenCount++;
                _comboStreak = _comboTimer > 0f ? Mathf.Min(_comboStreak + 1, 10) : 1;
                _comboTimer = 4.5f;
                int points = 10 + (_comboStreak >= 3 ? 5 : 0);
                AddScore(points);
                _currentSpeed = Mathf.Min(maxSpeed, startSpeed + _foodEatenCount * speedPerFood);
                _audio.PlayEat(_comboStreak);
                SpawnBurst(CellToWorld(_foodCell, -0.1f), FoodColor, 10);
                AddSegmentVisual(_snakeCells.Count - 1);
                UpdateSegmentColors();
                SpawnFood();

                if (!_hasBonus && _foodEatenCount % 5 == 0)
                    SpawnBonus();
            }
            else
            {
                _snakeCells.RemoveAt(_snakeCells.Count - 1);
            }

            if (willEatBonus)
            {
                _hasBonus = false;
                _bonusTransform.gameObject.SetActive(false);
                AddScore(30);
                _audio.PlayBonus();
                SpawnBurst(CellToWorld(_bonusCell, -0.1f), BonusColor, 16);
            }

            UpdateHud();
        }

        private void UpdateVisualPositions(float t)
        {
            for (int i = 0; i < _snakeCells.Count && i < _segmentTransforms.Count; i++)
            {
                Vector2Int cur = _snakeCells[i];
                Vector2Int prev = i < _prevCells.Count ? _prevCells[i] : cur;

                // Snap immediately across screen wraps so segments don't fly across the board
                bool wrapped = Mathf.Abs(cur.x - prev.x) > 1 || Mathf.Abs(cur.y - prev.y) > 1;
                Vector3 targetPos = CellToWorld(cur, i == 0 ? -0.10f : -0.05f);
                if (wrapped)
                {
                    _segmentTransforms[i].localPosition = targetPos;
                }
                else
                {
                    Vector3 prevPos = CellToWorld(prev, i == 0 ? -0.10f : -0.05f);
                    _segmentTransforms[i].localPosition = Vector3.Lerp(prevPos, targetPos, t);
                }
            }
        }

        private void AddScore(int delta)
        {
            _score += delta;
            if (_score > _bestScore)
            {
                _bestScore = _score;
                _isNewBest = true;
                PlayerPrefs.SetInt(BestScoreKey, _bestScore);
                PlayerPrefs.Save();
            }
        }

        private void SpawnFood()
        {
            Vector2Int cell = FindFreeCell();
            _foodCell = cell;
            _foodTransform.localPosition = CellToWorld(cell, -0.08f);
            _foodTransform.gameObject.SetActive(true);
        }

        private void SpawnBonus()
        {
            _bonusCell = FindFreeCell();
            _bonusTransform.localPosition = CellToWorld(_bonusCell, -0.10f);
            _bonusTransform.gameObject.SetActive(true);
            _hasBonus = true;
            _bonusTimer = 8.0f;
        }

        private Vector2Int FindFreeCell()
        {
            for (int attempt = 0; attempt < 250; attempt++)
            {
                var c = new Vector2Int(Random.Range(0, gridWidth), Random.Range(0, gridHeight));
                if (!IsCellOccupied(c)) return c;
            }
            for (int x = 0; x < gridWidth; x++)
            {
                for (int y = 0; y < gridHeight; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (!IsCellOccupied(c)) return c;
                }
            }
            return new Vector2Int(0, 0);
        }

        private bool IsCellOccupied(Vector2Int c)
        {
            for (int i = 0; i < _snakeCells.Count; i++)
                if (_snakeCells[i] == c) return true;
            if (_foodTransform != null && _foodTransform.gameObject.activeSelf && _foodCell == c) return true;
            if (_hasBonus && _bonusCell == c) return true;
            return false;
        }

        private void TriggerGameOver()
        {
            _audio.PlayCrash();
            _shakeTimer = 0.28f;
            if (_snakeCells.Count > 0)
                SpawnBurst(CellToWorld(_snakeCells[0], -0.15f), FoodColor, 22);
#if UNITY_ANDROID && !UNITY_EDITOR
            try { Handheld.Vibrate(); } catch { }
#endif
            ShowState(GameState.GameOver);
        }

        private void SpawnBurst(Vector3 worldPos, Color color, int count)
        {
            for (int i = 0; i < count; i++)
            {
                var go = CreateBlock(_fxRoot, "P", PrimitiveType.Cube);
                go.transform.localPosition = worldPos;
                float sz = Random.Range(0.14f, 0.26f);
                go.transform.localScale = new Vector3(sz, sz, 0.14f);
                var r = go.GetComponent<Renderer>();
                ApplyColor(r, color, color * 1.2f);
                float angle = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
                float spd = Random.Range(2.4f, 6.2f);
                _particles.Add(new BurstParticle
                {
                    Transform = go.transform,
                    Renderer = r,
                    Velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * spd,
                    Life = Random.Range(0.28f, 0.55f),
                    MaxLife = 0.55f,
                    Color = color
                });
            }
        }

        private void UpdateParticles()
        {
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                p.Life -= Time.deltaTime;
                if (p.Life <= 0f)
                {
                    if (p.Transform != null) Destroy(p.Transform.gameObject);
                    _particles.RemoveAt(i);
                    continue;
                }
                p.Velocity *= Mathf.Pow(0.25f, Time.deltaTime);
                p.Transform.localPosition += new Vector3(p.Velocity.x, p.Velocity.y, 0f) * Time.deltaTime;
                float s = Mathf.Clamp01(p.Life / p.MaxLife) * 0.28f;
                p.Transform.localScale = new Vector3(s, s, 0.12f);
                _particles[i] = p;
            }
        }

        private void UpdateCameraShake()
        {
            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.deltaTime;
                float mag = 0.32f * (_shakeTimer / 0.28f);
                _cam.transform.position = _baseCamPos + new Vector3(Random.Range(-mag, mag), Random.Range(-mag, mag), 0f);
            }
            else
            {
                _cam.transform.position = _baseCamPos;
            }
        }

        private void QueueDirection(Vector2Int newDir)
        {
            if (_state != GameState.Playing) return;
            if (_dirQueue.Count >= 2) return;

            Vector2Int lastDir = _direction;
            foreach (var d in _dirQueue) lastDir = d;

            if (newDir == lastDir || newDir == -lastDir) return;
            _dirQueue.Enqueue(newDir);
            _audio.PlayTurn();
        }

        private void ReadInput()
        {
            // Touch swipe input
            if (Touchscreen.current != null)
            {
                var touch = Touchscreen.current.primaryTouch;
                if (touch.press.wasPressedThisFrame)
                {
                    int touchId = touch.touchId.ReadValue();
                    if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touchId))
                    {
                        _swipeActive = false;
                    }
                    else
                    {
                        _swipeStart = touch.position.ReadValue();
                        _swipeActive = true;
                    }
                }
                else if (_swipeActive && touch.press.isPressed)
                {
                    Vector2 cur = touch.position.ReadValue();
                    Vector2 delta = cur - _swipeStart;
                    float threshold = Mathf.Max(34f, Screen.dpi > 10 ? Screen.dpi * 0.14f : 42f);
                    if (delta.magnitude >= threshold)
                    {
                        if (Mathf.Abs(delta.x) > Mathf.Abs(delta.y))
                            QueueDirection(delta.x > 0 ? Vector2Int.right : Vector2Int.left);
                        else
                            QueueDirection(delta.y > 0 ? Vector2Int.up : Vector2Int.down);
                        // Re-anchor so continuous drags can chain turns smoothly
                        _swipeStart = cur;
                    }
                }
                else if (touch.press.wasReleasedThisFrame)
                {
                    _swipeActive = false;
                }
            }

            // Keyboard fallback
            if (Keyboard.current != null)
            {
                var kb = Keyboard.current;
                if (_state == GameState.Playing)
                {
                    if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) QueueDirection(Vector2Int.up);
                    else if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) QueueDirection(Vector2Int.down);
                    else if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) QueueDirection(Vector2Int.left);
                    else if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) QueueDirection(Vector2Int.right);
                }

                if (kb.pKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                {
                    if (_state == GameState.Playing) TogglePause();
                    else if (_state == GameState.Paused) TogglePause();
                }
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame)
                {
                    if (_state == GameState.Title || _state == GameState.GameOver)
                        StartNewGame();
                    else if (_state == GameState.Paused)
                        TogglePause();
                }
            }
        }

        private void StartNewGame()
        {
            _audio.PlayButton();
            ResetSnake(true);
        }

        private void TogglePause()
        {
            _audio.PlayButton();
            if (_state == GameState.Playing) ShowState(GameState.Paused);
            else if (_state == GameState.Paused) ShowState(GameState.Playing);
        }

        private void ToggleWrapWalls()
        {
            _audio.PlayButton();
            _wrapWalls = !_wrapWalls;
            PlayerPrefs.SetInt(WrapWallsKey, _wrapWalls ? 1 : 0);
            PlayerPrefs.Save();
            UpdateBorderStyle();
            UpdateWrapLabel();
        }

        private void ToggleMute()
        {
            _muted = !_muted;
            _audio.Muted = _muted;
            PlayerPrefs.SetInt(MutedKey, _muted ? 1 : 0);
            PlayerPrefs.Save();
            if (_muteBtnText != null) _muteBtnText.text = _muted ? "SFX OFF" : "SFX ON";
            if (!_muted) _audio.PlayButton();
        }

        private void ShowState(GameState next)
        {
            _state = next;
            if (_titlePanel != null) _titlePanel.SetActive(next == GameState.Title);
            if (_pausePanel != null) _pausePanel.SetActive(next == GameState.Paused);
            if (_gameOverPanel != null) _gameOverPanel.SetActive(next == GameState.GameOver);
            if (_dpadPanel != null) _dpadPanel.SetActive(next == GameState.Playing);
            if (_pauseBtnText != null) _pauseBtnText.text = next == GameState.Paused ? "RESUME" : "PAUSE";

            if (_titleBestText != null) _titleBestText.text = $"BEST  {_bestScore}";
            if (next == GameState.GameOver)
            {
                _gameOverScoreText.text = $"SCORE  {_score}";
                _gameOverBestText.text = _isNewBest ? $"NEW BEST  {_bestScore}!" : $"BEST  {_bestScore}";
                _gameOverBestText.color = _isNewBest ? BonusColor : new Color(0.75f, 0.88f, 1f, 1f);
                _gameOverLenText.text = $"LENGTH  {_snakeCells.Count}";
            }
            UpdateWrapLabel();
            UpdateHud();
        }

        private void UpdateWrapLabel()
        {
            if (_wrapToggleText != null)
                _wrapToggleText.text = _wrapWalls ? "WALLS: WRAP" : "WALLS: SOLID";
        }

        private void UpdateHud()
        {
            if (_scoreText != null) _scoreText.text = $"SCORE\n{_score}";
            if (_bestText != null) _bestText.text = $"BEST\n{_bestScore}";
            if (_speedText != null) _speedText.text = $"SPD\n{_currentSpeed:0.0}";
        }

        // ---------------------------------------------------------------------
        // Procedural Mobile-Ready UI (Zero prefab dependencies)
        // ---------------------------------------------------------------------
        private void BuildUI()
        {
            var canvasGo = new GameObject("HUD_Canvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var root = canvasGo.transform;

            // Top HUD bar
            var hud = CreatePanel(root, "TopHUD", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -130f), new Vector2(0f, 160f), new Color(0.03f, 0.05f, 0.11f, 0.78f));
            _scoreText = CreateText(hud.transform, "SCORE\n0", 36, TextAnchor.MiddleCenter, HeadColor, new Vector2(0.02f, 0f), new Vector2(0.28f, 1f));
            _bestText = CreateText(hud.transform, $"BEST\n{_bestScore}", 34, TextAnchor.MiddleCenter, BorderColor, new Vector2(0.28f, 0f), new Vector2(0.54f, 1f));
            _speedText = CreateText(hud.transform, $"SPD\n{startSpeed:0.0}", 30, TextAnchor.MiddleCenter, new Color(0.8f, 0.86f, 0.96f), new Vector2(0.54f, 0f), new Vector2(0.72f, 1f));

            var muteBtn = CreateButton(hud.transform, _muted ? "SFX OFF" : "SFX ON", 22, new Vector2(0.73f, 0.2f), new Vector2(0.855f, 0.8f), new Color(0.11f, 0.18f, 0.30f, 0.95f), Color.white, ToggleMute);
            _muteBtnText = muteBtn.GetComponentInChildren<Text>();

            var pauseBtn = CreateButton(hud.transform, "PAUSE", 22, new Vector2(0.865f, 0.2f), new Vector2(0.98f, 0.8f), new Color(0.11f, 0.22f, 0.34f, 0.95f), BorderColor, TogglePause);
            _pauseBtnText = pauseBtn.GetComponentInChildren<Text>();

            // Subtle On-Screen D-Pad for instant thumb tapping
            _dpadPanel = CreatePanel(root, "DPad", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 235f), new Vector2(460f, 360f), new Color(0f, 0f, 0f, 0f));
            Color padBg = new Color(0.07f, 0.16f, 0.27f, 0.52f);
            Color padTxt = new Color(0.65f, 0.95f, 1.0f, 0.9f);
            CreateTapButton(_dpadPanel.transform, "^", 54, new Vector2(0.35f, 0.62f), new Vector2(0.65f, 0.98f), padBg, padTxt, () => QueueDirection(Vector2Int.up));
            CreateTapButton(_dpadPanel.transform, "v", 48, new Vector2(0.35f, 0.02f), new Vector2(0.65f, 0.38f), padBg, padTxt, () => QueueDirection(Vector2Int.down));
            CreateTapButton(_dpadPanel.transform, "<", 52, new Vector2(0.02f, 0.30f), new Vector2(0.32f, 0.68f), padBg, padTxt, () => QueueDirection(Vector2Int.left));
            CreateTapButton(_dpadPanel.transform, ">", 52, new Vector2(0.68f, 0.30f), new Vector2(0.98f, 0.68f), padBg, padTxt, () => QueueDirection(Vector2Int.right));

            // Title Overlay
            _titlePanel = CreatePanel(root, "TitlePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 700f), new Color(0.035f, 0.06f, 0.13f, 0.94f));
            AddOutline(_titlePanel, BorderColor, 3f);
            CreateText(_titlePanel.transform, "NEON SNAKE", 78, TextAnchor.MiddleCenter, HeadColor, new Vector2(0.05f, 0.68f), new Vector2(0.95f, 0.90f));
            _titleBestText = CreateText(_titlePanel.transform, $"BEST  {_bestScore}", 38, TextAnchor.MiddleCenter, BorderColor, new Vector2(0.1f, 0.54f), new Vector2(0.9f, 0.67f));
            CreateText(_titlePanel.transform, "SWIPE OR TAP D-PAD", 26, TextAnchor.MiddleCenter, new Color(0.72f, 0.80f, 0.92f), new Vector2(0.08f, 0.44f), new Vector2(0.92f, 0.53f));
            var wrapBtn = CreateButton(_titlePanel.transform, "WALLS: SOLID", 30, new Vector2(0.18f, 0.28f), new Vector2(0.82f, 0.41f), new Color(0.13f, 0.15f, 0.30f, 1f), Color.white, ToggleWrapWalls);
            _wrapToggleText = wrapBtn.GetComponentInChildren<Text>();
            CreateButton(_titlePanel.transform, "PLAY", 44, new Vector2(0.18f, 0.08f), new Vector2(0.82f, 0.23f), new Color(0.08f, 0.72f, 0.48f, 1f), Color.black, StartNewGame);

            // Pause Overlay
            _pausePanel = CreatePanel(root, "PausePanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(640f, 440f), new Color(0.035f, 0.06f, 0.13f, 0.95f));
            AddOutline(_pausePanel, BorderColor, 3f);
            CreateText(_pausePanel.transform, "PAUSED", 64, TextAnchor.MiddleCenter, BorderColor, new Vector2(0.05f, 0.62f), new Vector2(0.95f, 0.88f));
            CreateButton(_pausePanel.transform, "RESUME", 38, new Vector2(0.16f, 0.34f), new Vector2(0.84f, 0.54f), new Color(0.08f, 0.72f, 0.48f, 1f), Color.black, TogglePause);
            CreateButton(_pausePanel.transform, "RESTART", 34, new Vector2(0.16f, 0.10f), new Vector2(0.84f, 0.28f), new Color(0.16f, 0.22f, 0.38f, 1f), Color.white, StartNewGame);

            // Game Over Overlay
            _gameOverPanel = CreatePanel(root, "GameOverPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(760f, 660f), new Color(0.06f, 0.03f, 0.09f, 0.95f));
            AddOutline(_gameOverPanel, FoodColor, 3f);
            CreateText(_gameOverPanel.transform, "GAME OVER", 68, TextAnchor.MiddleCenter, FoodColor, new Vector2(0.05f, 0.72f), new Vector2(0.95f, 0.92f));
            _gameOverScoreText = CreateText(_gameOverPanel.transform, "SCORE  0", 48, TextAnchor.MiddleCenter, Color.white, new Vector2(0.1f, 0.55f), new Vector2(0.9f, 0.69f));
            _gameOverBestText = CreateText(_gameOverPanel.transform, "BEST  0", 38, TextAnchor.MiddleCenter, BonusColor, new Vector2(0.1f, 0.42f), new Vector2(0.9f, 0.54f));
            _gameOverLenText = CreateText(_gameOverPanel.transform, "LENGTH  4", 32, TextAnchor.MiddleCenter, new Color(0.75f, 0.84f, 0.96f), new Vector2(0.1f, 0.31f), new Vector2(0.9f, 0.41f));
            CreateButton(_gameOverPanel.transform, "PLAY AGAIN", 40, new Vector2(0.16f, 0.09f), new Vector2(0.84f, 0.25f), FoodColor, Color.white, StartNewGame);
        }

        private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 sizeDelta, Color bgColor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bgColor;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
            return go;
        }

        private static void AddOutline(GameObject go, Color color, float thickness)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = color;
            ol.effectDistance = new Vector2(thickness, -thickness);
        }

        private Text CreateText(Transform parent, string content, int fontSize, TextAnchor anchor, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var txt = go.AddComponent<Text>();
            txt.text = content;
            if (_uiFont != null) txt.font = _uiFont;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = anchor;
            txt.color = color;
            txt.raycastTarget = false;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return txt;
        }

        private Button CreateButton(Transform parent, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color bg, Color fg, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            CreateText(go.transform, label, fontSize, TextAnchor.MiddleCenter, fg, Vector2.zero, Vector2.one);
            return btn;
        }

        private void CreateTapButton(Transform parent, string label, int fontSize, Vector2 anchorMin, Vector2 anchorMax, Color bg, Color fg, System.Action onDown)
        {
            var go = new GameObject("Pad_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            AddOutline(go, new Color(0.1f, 0.85f, 1f, 0.45f), 2f);
            var tap = go.AddComponent<PointerDownButton>();
            tap.OnPressed = onDown;
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            CreateText(go.transform, label, fontSize, TextAnchor.MiddleCenter, fg, Vector2.zero, Vector2.one);
        }
    }
}