using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace PixelPets
{
    public enum PetStyle
    {
        GrayCat,
        Corgi,
        Hamster,
        TuxCorgi,
        BlackCat,
        FlowerBloom
    }

    public enum BottomPose
    {
        None,
        Rest,
        Peek
    }

    public enum DropAction
    {
        Settled,
        SwitchPet,
        ReturnToCenter
    }

    public struct PointD
    {
        public double X;
        public double Y;

        public PointD(double x, double y)
        {
            X = x;
            Y = y;
        }
    }

    public struct RectD
    {
        public double X;
        public double Y;
        public double Width;
        public double Height;

        public RectD(double x, double y, double width, double height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public double Left => X;
        public double Top => Y;
        public double Right => X + Width;
        public double Bottom => Y + Height;
        public double MidX => X + Width / 2.0;
        public double MidY => Y + Height / 2.0;

        public bool Contains(RectD inner)
        {
            return inner.Left >= Left &&
                   inner.Top >= Top &&
                   inner.Right <= Right &&
                   inner.Bottom <= Bottom;
        }
    }

    public static class PetStyleInfo
    {
        public static readonly PetStyle[] All =
        {
            PetStyle.GrayCat,
            PetStyle.Corgi,
            PetStyle.Hamster,
            PetStyle.TuxCorgi,
            PetStyle.BlackCat,
            PetStyle.FlowerBloom
        };

        public static string Key(this PetStyle style) => style.ToString();

        public static string Title(this PetStyle style)
        {
            switch (style)
            {
                case PetStyle.GrayCat: return "灰猫";
                case PetStyle.Corgi: return "柯基";
                case PetStyle.Hamster: return "饼干仓鼠";
                case PetStyle.TuxCorgi: return "礼服柯基";
                case PetStyle.BlackCat: return "黑猫";
                case PetStyle.FlowerBloom: return "花开";
                default: return "灰猫";
            }
        }

        // Windows sprite coordinates, measured from top-left.
        public static RectD Eyes(this PetStyle style)
        {
            switch (style)
            {
                case PetStyle.GrayCat: return new RectD(84, 66, 78, 24);
                case PetStyle.Corgi: return new RectD(72, 66, 90, 18);
                case PetStyle.Hamster: return new RectD(72, 72, 102, 24);
                case PetStyle.TuxCorgi: return new RectD(78, 66, 96, 18);
                case PetStyle.BlackCat: return new RectD(72, 72, 108, 18);
                case PetStyle.FlowerBloom: return new RectD(78, 60, 108, 24);
                default: return new RectD(84, 66, 78, 24);
            }
        }

        public static PetStyle Next(this PetStyle style)
        {
            int idx = Array.IndexOf(All, style);
            return All[(idx + 1) % All.Length];
        }

        public static bool TryParse(string value, out PetStyle style)
        {
            return Enum.TryParse(value, ignoreCase: false, out style) && Array.IndexOf(All, style) >= 0;
        }
    }

    /// <summary>
    /// Windows screen coordinates: x grows right, y grows down; Position is the pet's top-left corner.
    /// </summary>
    public sealed class PetModel
    {
        public const double PetWidth = 216.0;
        public const double PetHeight = 204.0;

        public PointD Position;
        public PetStyle Style;
        public BottomPose Pose { get; private set; } = BottomPose.None;

        private BottomPose _nextPose = BottomPose.Rest;
        private bool _detached;

        public PetModel(PointD position, PetStyle style)
        {
            Position = position;
            Style = style;
        }

        public void Drag(PointD point, RectD work)
        {
            Position = point;
            if (Pose != BottomPose.None && (point.Y + PetHeight) < work.Bottom - 40.0)
            {
                _detached = true;
            }
        }

        public DropAction Drop(RectD work)
        {
            double centerX = Position.X + PetWidth / 2.0;
            double bottom = Position.Y + PetHeight;

            if (centerX >= work.Left && centerX <= work.Right && bottom >= work.Bottom - 18.0)
            {
                if (Pose == BottomPose.None || _detached)
                {
                    Pose = _nextPose;
                    _nextPose = (Pose == BottomPose.Rest) ? BottomPose.Peek : BottomPose.Rest;
                }
                _detached = false;
                Position.X = Clamp(Position.X, work.Left, work.Right - PetWidth);
                Position.Y = work.Bottom - PetHeight;
                return DropAction.Settled;
            }

            Pose = BottomPose.None;
            _detached = false;

            RectD eyes = Style.Eyes();
            double eyeLeft = Position.X + eyes.Left;
            double eyeRight = Position.X + eyes.Right;
            double eyeBottom = Position.Y + eyes.Bottom;

            if (eyeRight <= work.Left || eyeLeft >= work.Right || eyeBottom <= work.Top)
            {
                ClampTo(work);
                return DropAction.SwitchPet;
            }

            if (Position.X < work.Left - 1.0 ||
                Position.X + PetWidth > work.Right + 1.0 ||
                Position.Y < work.Top - 1.0)
            {
                return DropAction.ReturnToCenter;
            }

            ClampTo(work);
            return DropAction.Settled;
        }

        public void ResetPose()
        {
            Pose = BottomPose.None;
            _detached = false;
        }

        public void ClampTo(RectD work)
        {
            Position.X = Clamp(Position.X, work.Left, work.Right - PetWidth);
            Position.Y = Clamp(Position.Y, work.Top, work.Bottom - PetHeight);
        }

        public static PointD Center(RectD work)
        {
            return new PointD(work.MidX - PetWidth / 2.0, work.MidY - PetHeight / 2.0);
        }

        public static double Clamp(double value, double lower, double upper)
        {
            double effectiveUpper = Math.Max(lower, upper);
            return Math.Max(lower, Math.Min(value, effectiveUpper));
        }
    }

    [DataContract]
    public sealed class PixelRect
    {
        [DataMember(Name = "x")] public double X { get; set; }
        [DataMember(Name = "y")] public double Y { get; set; }
        [DataMember(Name = "width")] public double Width { get; set; }
        [DataMember(Name = "height")] public double Height { get; set; }
        [DataMember(Name = "color")] public string Color { get; set; }

        public RectD Bounds => new RectD(X, Y, Width, Height);

        public PixelRect Clone()
        {
            return new PixelRect
            {
                X = X,
                Y = Y,
                Width = Width,
                Height = Height,
                Color = Color
            };
        }
    }

    [DataContract]
    public sealed class SpriteCatalog
    {
        [DataMember(Name = "palette")]
        public Dictionary<string, int[]> Palette { get; set; }

        [DataMember(Name = "frames")]
        public Dictionary<string, Dictionary<string, PixelRect[]>> Frames { get; set; }

        [DataMember(Name = "mats")]
        public Dictionary<string, string[]> Mats { get; set; }

        private static readonly double[][] CushionSpecs =
        {
            new double[] { 2, 30, 32, 4, 0 },
            new double[] { 0, 31, 36, 2, 0 },
            new double[] { 2, 31, 32, 2, 1 },
            new double[] { 3, 30, 30, 2, 2 },
            new double[] { 1, 31, 34, 1, 2 },
            new double[] { 4, 30, 28, 1, 3 },
            new double[] { 3, 32, 30, 1, 1 }
        };

        public static SpriteCatalog LoadEmbedded()
        {
            Assembly asm = typeof(SpriteCatalog).Assembly;
            using (Stream stream = asm.GetManifestResourceStream("sprites.json"))
            {
                if (stream == null)
                {
                    throw new FileNotFoundException("Embedded resource 'sprites.json' was not found.");
                }
                return LoadFromStream(stream);
            }
        }

        public static SpriteCatalog LoadFromFile(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            {
                return LoadFromStream(stream);
            }
        }

        public static SpriteCatalog LoadFromStream(Stream stream)
        {
            var settings = new DataContractJsonSerializerSettings
            {
                UseSimpleDictionaryFormat = true
            };
            var serializer = new DataContractJsonSerializer(typeof(SpriteCatalog), settings);
            var catalog = (SpriteCatalog)serializer.ReadObject(stream);
            if (catalog == null || catalog.Palette == null || catalog.Frames == null || catalog.Mats == null)
            {
                throw new InvalidDataException("Invalid sprites.json structure.");
            }
            return catalog;
        }

        private static double Fold(double y)
        {
            return y <= 138.0 ? 75.0 + y * 0.72 : 174.36 + (y - 138.0) * 0.46;
        }

        public List<PixelRect> GetRectangles(PetStyle style, int tail, bool blink, BottomPose pose, bool lookRight = false)
        {
            string key = string.Format("{0}-{1}", Math.Abs(tail) % 2, (blink || pose == BottomPose.Rest) ? 1 : 0);
            var result = new List<PixelRect>();

            if (Frames.TryGetValue(style.Key(), out var styleFrames) &&
                styleFrames.TryGetValue(key, out var rawRects))
            {
                foreach (var r in rawRects)
                {
                    result.Add(r.Clone());
                }
            }

            if (pose == BottomPose.None)
            {
                return result;
            }

            result.RemoveAll(r => string.Equals(r.Color, "Shadow", StringComparison.Ordinal));
            RectD eyes = style.Eyes();

            foreach (var r in result)
            {
                double end = Fold(r.Y + r.Height);
                if (pose == BottomPose.Peek && !blink &&
                    string.Equals(r.Color, "Dark", StringComparison.Ordinal) &&
                    eyes.Contains(r.Bounds))
                {
                    r.X += lookRight ? 3.0 : -3.0;
                }
                r.Y = Fold(r.Y);
                r.Height = end - r.Y;
            }

            double lowest = result.Count > 0 ? result.Max(r => r.Y + r.Height) : 192.0;
            double shift = 192.0 - lowest;
            foreach (var r in result)
            {
                r.Y += shift;
            }

            string[] matColors = Mats[style.Key()];
            var combined = new List<PixelRect>(CushionSpecs.Length + result.Count);
            foreach (var spec in CushionSpecs)
            {
                combined.Add(new PixelRect
                {
                    X = spec[0] * 6.0,
                    Y = spec[1] * 6.0,
                    Width = spec[2] * 6.0,
                    Height = spec[3] * 6.0,
                    Color = "#" + matColors[(int)spec[4]]
                });
            }
            combined.AddRange(result);
            return combined;
        }
    }

    public sealed class HourlySchedule
    {
        public TimeSpan Interval { get; }
        public TimeSpan Duration { get; }
        public DateTime NextAppearance { get; private set; }
        public DateTime? HideAt { get; private set; }

        public HourlySchedule(DateTime now, TimeSpan? interval = null, TimeSpan? duration = null)
        {
            Interval = interval ?? TimeSpan.FromHours(1);
            Duration = duration ?? TimeSpan.FromSeconds(30);
            NextAppearance = now + Interval;
        }

        /// <summary>
        /// A due appearance waits for the active, awake desktop; missed hours do not stack.
        /// </summary>
        public bool Update(DateTime now, bool interactive)
        {
            if (HideAt.HasValue)
            {
                if (now >= HideAt.Value || !interactive)
                {
                    HideAt = null;
                    NextAppearance = now + Interval;
                }
            }
            else if (now >= NextAppearance && interactive)
            {
                HideAt = now + Duration;
            }

            return HideAt.HasValue;
        }
    }
}
