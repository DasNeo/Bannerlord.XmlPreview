using System.Windows;
using Xunit;

namespace Bannerlord.XmlPreview.VisualRegression.Tests;

/// <summary>A TextWidget is a Widget: its children render and lay out against the text frame.</summary>
public sealed class TextWidgetChildrenTests
{
    // Sort headers put the arrow inside the label, right-aligned and pushed past its edge.
    private const string Xml = """
        <Prefab><Constants/><Window>
          <Widget WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="200" SuggestedHeight="100"><Children>
            <TextWidget Id="Label" Text="Name" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="80" SuggestedHeight="20" ClipContents="false"><Children>
              <Widget Id="Arrow" WidthSizePolicy="Fixed" HeightSizePolicy="Fixed" SuggestedWidth="10" SuggestedHeight="10"
                HorizontalAlignment="Right" VerticalAlignment="Center" PositionXOffset="24"/>
            </Children></TextWidget>
          </Children></Widget>
        </Window></Prefab>
        """;

    [Fact]
    public void ChildrenOfATextWidgetRenderAgainstItsFrame()
    {
        SnapshotCaptureTests.Sta(() =>
        {
            var (root, _) = ListScenarioTests.Render(Xml, _ => []);
            var label = ListScenarioTests.Single(root, "Label");
            var arrow = ListScenarioTests.Single(root, "Arrow");
            var offset = arrow.TranslatePoint(new Point(), label);
            Assert.Equal(80 - 10 + 24, offset.X, 1);
            Assert.Equal((20 - 10) / 2d, offset.Y, 1);
            Assert.Equal(10, arrow.ActualWidth, 1);
            return 0;
        });
    }
}
