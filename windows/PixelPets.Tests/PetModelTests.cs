using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace PixelPets.Tests
{
    public class PetModelTests
    {
        // Negative-coordinate secondary monitor work area (Windows top-left coordinates).
        private readonly RectD _work = new RectD(-1280, 40, 1280, 760);

        [Fact]
        public void BottomPoseRequiresVerticalDetachmentToToggle()
        {
            foreach (PetStyle style in PetStyleInfo.All)
            {
                // Work bottom is 40 + 760 = 800; pet height is 204 => settled top = 596.
                var pet = new PetModel(new PointD(-500, 588), style);
                Assert.Equal(DropAction.Settled, pet.Drop(_work));
                Assert.Equal(BottomPose.Rest, pet.Pose);
                Assert.Equal(_work.Bottom - PetModel.PetHeight, pet.Position.Y, 3);

                // Horizontal dragging along the bottom edge must not toggle.
                pet.Drag(new PointD(-450, 596), _work);
                Assert.Equal(DropAction.Settled, pet.Drop(_work));
                Assert.Equal(BottomPose.Rest, pet.Pose);

                // Dragging upward > 40px then returning toggles to Peek.
                pet.Drag(new PointD(-450, 555), _work);
                pet.Drag(new PointD(-450, 596), _work);
                Assert.Equal(DropAction.Settled, pet.Drop(_work));
                Assert.Equal(BottomPose.Peek, pet.Pose);

                // Dragging away undocks to None.
                pet.Drag(new PointD(-450, 450), _work);
                Assert.Equal(DropAction.Settled, pet.Drop(_work));
                Assert.Equal(BottomPose.None, pet.Pose);

                // Returning to bottom docks back to Rest.
                pet.Drag(new PointD(-450, 596), _work);
                Assert.Equal(DropAction.Settled, pet.Drop(_work));
                Assert.Equal(BottomPose.Rest, pet.Pose);
            }
        }

        [Fact]
        public void EyesMustBeCompletelyOutsideBeforeChangingPet()
        {
            foreach (PetStyle style in PetStyleInfo.All)
            {
                RectD eyes = style.Eyes();
                var pet = new PetModel(new PointD(_work.Left - eyes.Right + 1, 200), style);
                Assert.Equal(DropAction.ReturnToCenter, pet.Drop(_work));

                pet.Position.X = _work.Left - eyes.Right;
                Assert.Equal(DropAction.SwitchPet, pet.Drop(_work));

                pet.Position = new PointD(_work.Right - eyes.Left - 1, 200);
                Assert.Equal(DropAction.ReturnToCenter, pet.Drop(_work));

                pet.Position.X = _work.Right - eyes.Left;
                Assert.Equal(DropAction.SwitchPet, pet.Drop(_work));

                pet.Position = new PointD(-500, _work.Top - eyes.Bottom);
                Assert.Equal(DropAction.SwitchPet, pet.Drop(_work));
            }
        }

        [Fact]
        public void BottomContactTakesPriorityOverSideCrossing()
        {
            var pet = new PetModel(new PointD(_work.Left - 20, _work.Bottom - PetModel.PetHeight), PetStyle.GrayCat);
            Assert.Equal(DropAction.Settled, pet.Drop(_work));
            Assert.Equal(BottomPose.Rest, pet.Pose);
            Assert.Equal(_work.Left, pet.Position.X, 3);
        }

        [Fact]
        public void ScreenClampAndCenterWithNegativeMonitorCoordinates()
        {
            var pet = new PetModel(new PointD(-2000, 2000), PetStyle.GrayCat);
            pet.ClampTo(_work);
            Assert.Equal(_work.Left, pet.Position.X, 3);
            Assert.Equal(_work.Bottom - PetModel.PetHeight, pet.Position.Y, 3);

            PointD center = PetModel.Center(_work);
            Assert.Equal(_work.MidX, center.X + PetModel.PetWidth / 2.0, 3);
            Assert.Equal(_work.MidY, center.Y + PetModel.PetHeight / 2.0, 3);

            PetStyle cycled = PetStyleInfo.All.Aggregate(PetStyle.GrayCat, (curr, _) => curr.Next());
            Assert.Equal(PetStyle.GrayCat, cycled);
        }

        [Fact]
        public void AllSpriteVariantsAndCushionPawAlignment()
        {
            SpriteCatalog catalog = SpriteCatalog.LoadEmbedded();
            Assert.Equal(6, catalog.Frames.Count);

            foreach (PetStyle style in PetStyleInfo.All)
            {
                Assert.Equal(4, catalog.Frames[style.Key()].Count);
                for (int tail = 0; tail <= 1; tail++)
                {
                    foreach (bool blink in new[] { false, true })
                    {
                        var normal = catalog.GetRectangles(style, tail, blink, BottomPose.None);
                        Assert.True(normal.Count >= 30);
                        Assert.All(normal, r =>
                        {
                            Assert.True(r.Width > 0 && r.Height > 0);
                            Assert.True(catalog.Palette.ContainsKey(r.Color));
                        });

                        foreach (BottomPose pose in new[] { BottomPose.Rest, BottomPose.Peek })
                        {
                            var rects = catalog.GetRectangles(style, tail, blink, pose);
                            var mat = rects.Where(r => r.Color.StartsWith("#", StringComparison.Ordinal)).ToList();
                            var pet = rects.Where(r => !r.Color.StartsWith("#", StringComparison.Ordinal)).ToList();

                            Assert.Equal(7, mat.Count);
                            Assert.Equal(204.0, mat.Max(r => r.Y + r.Height), 3);
                            Assert.Equal(192.0, pet.Max(r => r.Y + r.Height), 3);
                            Assert.DoesNotContain(pet, r => r.Color == "Shadow");
                        }
                    }
                }
            }
        }

        [Fact]
        public void HourlyWaitsForUnlockedAwakeSessionAndHidesAfter30Seconds()
        {
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var clock = new HourlySchedule(start);

            Assert.False(clock.Update(start.AddSeconds(3599), interactive: true));
            Assert.False(clock.Update(start.AddSeconds(3600), interactive: false));
            Assert.False(clock.Update(start.AddSeconds(7200), interactive: false));
            Assert.True(clock.Update(start.AddSeconds(7201), interactive: true));
            Assert.True(clock.Update(start.AddSeconds(7230), interactive: true));
            Assert.False(clock.Update(start.AddSeconds(7231), interactive: true));
            Assert.False(clock.Update(start.AddSeconds(10830), interactive: true));
            Assert.True(clock.Update(start.AddSeconds(10831), interactive: true));
            Assert.False(clock.Update(start.AddSeconds(10832), interactive: false));
        }
    }
}
