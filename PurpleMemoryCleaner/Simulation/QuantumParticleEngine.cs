using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace PurpleMemoryCleaner.Simulation
{
    public enum ParticleState
    {
        Normal,
        Charging,
        Shockwave
    }

    public class QuantumParticle
    {
        public double Distance { get; set; }
        public double Angle { get; set; }
        public double AngularSpeed { get; set; }
        public double BaseRadius { get; set; }
        public double Size { get; set; }
        public int ColorIndex { get; set; }
        public double Alpha { get; set; }
        public double Phase { get; set; }
    }

    public class QuantumParticleHost : FrameworkElement
    {
        private readonly VisualCollection _children;
        private readonly DrawingVisual _drawingVisual;
        private readonly List<QuantumParticle> _particles = new();
        private readonly Random _rand = new();
        private readonly Stopwatch _frameStopwatch = Stopwatch.StartNew();
        private double _lastFrameSeconds = 0.0;

        public ParticleState CurrentState { get; private set; } = ParticleState.Normal;
        private double _stateTimer = 0.0;
        private double _shockwaveRadius = 0.0;
        private double _shockwaveOpacity = 1.0;

        public double MemoryLoadFactor { get; set; } = 0.45; // 0.0 to 1.0
        private bool _isPaused = false;
        public bool IsPaused
        {
            get => _isPaused;
            set
            {
                if (_isPaused != value)
                {
                    _isPaused = value;
                    if (_isPaused)
                    {
                        UnsubscribeRendering();
                    }
                    else
                    {
                        _lastFrameSeconds = _frameStopwatch.Elapsed.TotalSeconds;
                        if (IsLoaded)
                        {
                            SubscribeRendering();
                        }
                    }
                }
            }
        }

        private static readonly Color[] NebulaColors = new[]
        {
            Color.FromArgb(240, 224, 170, 255), // 0: Radiant lavender
            Color.FromArgb(220, 199, 125, 255), // 1: Bright violet
            Color.FromArgb(200, 157, 78, 221),  // 2: Deep purple
            Color.FromArgb(210, 114, 9, 183),   // 3: Royal violet
            Color.FromArgb(230, 255, 0, 127),   // 4: Neon magenta
            Color.FromArgb(220, 0, 240, 255)    // 5: Electric cyan spark
        };

        // Pre-cached and frozen brushes / pens to eliminate per-frame GC allocations
        private const int AlphaSteps = 32;
        private readonly SolidColorBrush[,] _frozenParticleBrushes = new SolidColorBrush[NebulaColors.Length, AlphaSteps];
        private readonly Pen[,] _frozenTrailPens = new Pen[NebulaColors.Length, AlphaSteps];
        private readonly Pen[] _frozenShockwavePens = new Pen[AlphaSteps];
        private readonly Pen[] _frozenOuterWavePens = new Pen[AlphaSteps];
        private readonly RadialGradientBrush[] _frozenGlowBrushes = new RadialGradientBrush[11]; // 0% to 100% in 10% steps

        private bool _isRenderingSubscribed = false;

        public QuantumParticleHost()
        {
            _children = new VisualCollection(this);
            _drawingVisual = new DrawingVisual();
            _children.Add(_drawingVisual);

            InitializeFrozenResourceCache();
            InitializeParticles(175);

            Loaded += (_, _) => { if (!IsPaused) SubscribeRendering(); };
            Unloaded += (_, _) => UnsubscribeRendering();
            SubscribeRendering();
        }

        private void SubscribeRendering()
        {
            if (!_isRenderingSubscribed)
            {
                CompositionTarget.Rendering += OnRendering;
                _isRenderingSubscribed = true;
            }
        }

        private void UnsubscribeRendering()
        {
            if (_isRenderingSubscribed)
            {
                CompositionTarget.Rendering -= OnRendering;
                _isRenderingSubscribed = false;
            }
        }

        private void InitializeFrozenResourceCache()
        {
            // 1. Particle Brushes and Trail Pens (quantized by alpha steps)
            for (int c = 0; c < NebulaColors.Length; c++)
            {
                var baseCol = NebulaColors[c];
                for (int a = 0; a < AlphaSteps; a++)
                {
                    byte alphaByte = (byte)Math.Clamp((a / (double)(AlphaSteps - 1)) * 255, 0, 255);

                    var brush = new SolidColorBrush(Color.FromArgb(alphaByte, baseCol.R, baseCol.G, baseCol.B));
                    brush.Freeze();
                    _frozenParticleBrushes[c, a] = brush;

                    byte trailAlpha = (byte)(alphaByte * 0.4);
                    var trailPen = new Pen(new SolidColorBrush(Color.FromArgb(trailAlpha, baseCol.R, baseCol.G, baseCol.B)), 1.5);
                    trailPen.Freeze();
                    _frozenTrailPens[c, a] = trailPen;
                }
            }

            // 2. Shockwave Pens
            for (int a = 0; a < AlphaSteps; a++)
            {
                double opacity = a / (double)(AlphaSteps - 1);
                byte mainA = (byte)(opacity * 240);
                var mainPen = new Pen(new SolidColorBrush(Color.FromArgb(mainA, 224, 170, 255)), Math.Max(0.5, 3.0 * opacity));
                mainPen.Freeze();
                _frozenShockwavePens[a] = mainPen;

                byte outerA = (byte)(opacity * 120);
                var outerPen = new Pen(new SolidColorBrush(Color.FromArgb(outerA, 0, 240, 255)), Math.Max(0.5, 1.5 * opacity));
                outerPen.Freeze();
                _frozenOuterWavePens[a] = outerPen;
            }

            // 3. Central Ambient Glow Brushes (quantized by 10% memory brackets)
            for (int i = 0; i <= 10; i++)
            {
                double load = i / 10.0;
                var glowRadial = new RadialGradientBrush(
                    Color.FromArgb((byte)(40 + load * 50), 157, 78, 221),
                    Color.FromArgb(0, 7, 3, 15));
                glowRadial.Freeze();
                _frozenGlowBrushes[i] = glowRadial;
            }
        }

        protected override int VisualChildrenCount => _children.Count;
        protected override Visual GetVisualChild(int index) => _children[index];

        private void InitializeParticles(int count)
        {
            _particles.Clear();
            for (int i = 0; i < count; i++)
            {
                double angle = _rand.NextDouble() * Math.PI * 2;
                double dist = 40 + _rand.NextDouble() * 160;
                double speed = (0.015 + _rand.NextDouble() * 0.035) * (_rand.Next(2) == 0 ? 1 : -1);

                _particles.Add(new QuantumParticle
                {
                    Angle = angle,
                    Distance = dist,
                    BaseRadius = dist,
                    AngularSpeed = speed,
                    Size = 1.6 + _rand.NextDouble() * 3.2,
                    ColorIndex = _rand.Next(NebulaColors.Length),
                    Alpha = 0.4 + _rand.NextDouble() * 0.6,
                    Phase = _rand.NextDouble() * Math.PI * 2
                });
            }
        }

        public void TriggerPurgeAnimation()
        {
            CurrentState = ParticleState.Charging;
            _stateTimer = 0.0;
        }

        public void TriggerShockwave()
        {
            CurrentState = ParticleState.Shockwave;
            _stateTimer = 0.0;
            _shockwaveRadius = 20.0;
            _shockwaveOpacity = 1.0;
        }

        private void OnRendering(object? sender, EventArgs e)
        {
            if (IsPaused || ActualWidth <= 0 || ActualHeight <= 0) return;

            // Framerate-independent delta time calculation
            double currentSeconds = _frameStopwatch.Elapsed.TotalSeconds;
            double dt = currentSeconds - _lastFrameSeconds;
            _lastFrameSeconds = currentSeconds;

            // Guard against large leaps (e.g. window un-minimized or paused)
            if (dt <= 0.0 || dt > 0.1)
            {
                dt = 0.01667;
            }
            double dtFactor = dt / 0.016667; // Normalized to 60 FPS standard

            double cx = ActualWidth / 2.0;
            double cy = ActualHeight / 2.0;

            // State management using exact wall-clock seconds
            if (CurrentState == ParticleState.Charging)
            {
                _stateTimer += dt;
                if (_stateTimer > 0.45)
                {
                    TriggerShockwave();
                }
            }
            else if (CurrentState == ParticleState.Shockwave)
            {
                _stateTimer += dt;
                _shockwaveRadius += (7.5 * 60.0) * dt;
                _shockwaveOpacity = Math.Max(0.0, 1.0 - (_stateTimer / 0.75));

                if (_stateTimer > 0.75)
                {
                    CurrentState = ParticleState.Normal;
                    _stateTimer = 0.0;
                }
            }

            // Render frame with pre-frozen brushes (zero allocations per frame)
            using (var dc = _drawingVisual.RenderOpen())
            {
                double speedFactor = 1.0 + MemoryLoadFactor * 1.5;

                // Center glow backdrop
                int glowIndex = Math.Clamp((int)Math.Round(MemoryLoadFactor * 10.0), 0, 10);
                double glowRadius = 130 + MemoryLoadFactor * 40;
                dc.DrawEllipse(_frozenGlowBrushes[glowIndex], null, new Point(cx, cy), glowRadius, glowRadius);

                // Draw shockwave if active
                if (CurrentState == ParticleState.Shockwave && _shockwaveOpacity > 0.01)
                {
                    int shockAlphaStep = Math.Clamp((int)Math.Round(_shockwaveOpacity * (AlphaSteps - 1)), 0, AlphaSteps - 1);
                    dc.DrawEllipse(null, _frozenShockwavePens[shockAlphaStep], new Point(cx, cy), _shockwaveRadius, _shockwaveRadius);

                    double outerRadius = Math.Max(5, _shockwaveRadius - 15);
                    dc.DrawEllipse(null, _frozenOuterWavePens[shockAlphaStep], new Point(cx, cy), outerRadius, outerRadius);
                }

                // Update & Render Particles
                foreach (var p in _particles)
                {
                    p.Phase += 0.04 * dtFactor;

                    if (CurrentState == ParticleState.Charging)
                    {
                        // Gravitational collapse towards center
                        p.Distance = Math.Max(15, p.Distance - 6.5 * dtFactor);
                        p.Angle += p.AngularSpeed * 3.5 * dtFactor;
                    }
                    else if (CurrentState == ParticleState.Shockwave)
                    {
                        // Explosive outward push
                        p.Distance = Math.Min(220, p.Distance + 8.0 * dtFactor);
                        p.Angle += p.AngularSpeed * 2.0 * dtFactor;
                    }
                    else
                    {
                        // Normal orbit with breathing motion
                        p.Angle += p.AngularSpeed * speedFactor * dtFactor;
                        double breathing = Math.Sin(p.Phase) * 6.0;
                        p.Distance = Math.Clamp(p.BaseRadius + breathing, 35, Math.Min(cx, cy) - 20);
                    }

                    // Compute XY
                    double px = cx + Math.Cos(p.Angle) * p.Distance;
                    double py = cy + Math.Sin(p.Angle) * p.Distance;

                    // Dynamic alpha quantized into 32 pre-frozen brush steps
                    double dynamicAlpha = Math.Clamp(p.Alpha * (0.7 + 0.3 * Math.Sin(p.Phase)), 0.0, 1.0);
                    int alphaStep = Math.Clamp((int)Math.Round(dynamicAlpha * (AlphaSteps - 1)), 0, AlphaSteps - 1);

                    var pBrush = _frozenParticleBrushes[p.ColorIndex, alphaStep];
                    double radius = p.Size * (CurrentState == ParticleState.Charging ? 1.4 : 1.0);

                    // Render particle
                    dc.DrawEllipse(pBrush, null, new Point(px, py), radius, radius);

                    // Draw subtle motion trail using pre-frozen trail pen
                    if (CurrentState == ParticleState.Charging || speedFactor > 1.8)
                    {
                        double prevAngle = p.Angle - p.AngularSpeed * 1.5 * dtFactor;
                        double prevX = cx + Math.Cos(prevAngle) * (p.Distance + 2.0);
                        double prevY = cy + Math.Sin(prevAngle) * (p.Distance + 2.0);
                        var trailPen = _frozenTrailPens[p.ColorIndex, alphaStep];
                        dc.DrawLine(trailPen, new Point(prevX, prevY), new Point(px, py));
                    }
                }
            }
        }
    }
}
