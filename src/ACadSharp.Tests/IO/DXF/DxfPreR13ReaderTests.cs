using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Tests.TestModels;
using CSMath;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DXF;

/// <summary>
/// Files before R13 have neither subclass markers nor owner handles. The samples hold the same drawing
/// as the ones in <see cref="DWG.DwgPreR13ReaderTests"/>, the expected values are the same.
/// </summary>
public class DxfPreR13ReaderTests : CadReaderTestsBase<DxfReader>
{
	public static TheoryData<FileModel> PreR13DxfFilePaths { get; } = new();

	static DxfPreR13ReaderTests()
	{
		loadSamples("", "_AC1006_ascii", "dxf", PreR13DxfFilePaths);
		loadSamples("", "_AC1006_binary", "dxf", PreR13DxfFilePaths);
		loadSamples("", "_AC1009_ascii", "dxf", PreR13DxfFilePaths);
		loadSamples("", "_AC1009_binary", "dxf", PreR13DxfFilePaths);
	}

	public DxfPreR13ReaderTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void AnonymousBlocks(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		DimensionLinear dimension = doc.ModelSpace.Entities.OfType<DimensionLinear>().First();
		Assert.True(dimension.Block.IsAnonymous);

		//The block holds the geometry of the dimension
		Assert.Equal(3, dimension.Block.Entities.OfType<Line>().Count());
		Assert.Equal(2, dimension.Block.Entities.OfType<Solid>().Count());
		Assert.Equal(3, dimension.Block.Entities.OfType<Point>().Count(p => p.Layer.Name == "DEFPOINTS"));

		IEnumerable<string> names = doc.BlockRecords.Where(b => b.IsAnonymous).Select(b => b.Name);
		Assert.All(names, n => Assert.Matches(@"^\*[DTUX]\d+$", n));
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void Arc(FileModel test)
	{
		Arc arc = this.getDocument(test).ModelSpace.Entities.OfType<Arc>().Single();

		Assert.Equal(56.351792, arc.Center.X, 6);
		Assert.Equal(4.697602, arc.Center.Y, 6);
		Assert.Equal(3.044494, arc.Radius, 6);
		Assert.Equal(MathHelper.DegToRad(341.043545), arc.StartAngle, 6);
		Assert.Equal(MathHelper.DegToRad(161.043545), arc.EndAngle, 6);
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void Attributes(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		//The attributes follow their insert, nothing else links them to it
		Assert.Empty(doc.ModelSpace.Entities.OfType<AttributeEntity>());
		Assert.Empty(doc.ModelSpace.Entities.OfType<Seqend>());

		Insert insert = doc.ModelSpace.Entities.OfType<Insert>().Single(i => i.Block.Name == "MYBLOCK");
		Assert.Equal("LAYER1", insert.Layer.Name);
		Assert.Equal(920.679627, insert.InsertPoint.X, 6);
		Assert.Equal(16.352854, insert.InsertPoint.Y, 6);
		Assert.Equal(0.363374, insert.XScale, 6);

		AttributeEntity attribute = insert.Attributes.Single();
		Assert.Equal("ATTINFO", attribute.Tag);
		Assert.Equal("17", attribute.Value);
		Assert.Equal(1.816868, attribute.Height, 6);
		Assert.Equal(doc, attribute.Document);
		Assert.Equal(insert, attribute.Owner);

		insert = doc.ModelSpace.Entities.OfType<Insert>().Single(i => i.Attributes.Count == 3);
		Assert.Equal("MY_BLOCK_V2", insert.Block.Name);
		Assert.Equal(
			new[] { "MULTI_LINE_ATT_001", "PRESET_ATT", "VERIFY_ATT" },
			insert.Attributes.Select(a => a.Tag));
		Assert.Equal(
			new[] { "my multi line text for the attrrib", "hello", "bla bla" },
			insert.Attributes.Select(a => a.Value));
		Assert.All(insert.Attributes, a => Assert.Equal("0", a.Layer.Name));

		Assert.Equal(4, insert.Block.Entities.OfType<AttributeDefinition>().Count());
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void Dimensions(FileModel test)
	{
		List<Dimension> dimensions = this.getDocument(test).ModelSpace.Entities.OfType<Dimension>().ToList();

		Assert.Equal(3, dimensions.OfType<DimensionLinear>().Count());
		//The linear dimension derives from the aligned one
		Assert.Equal(2, dimensions.Count(d => d.GetType() == typeof(DimensionAligned)));
		Assert.Single(dimensions.OfType<DimensionAngular2Line>());
		Assert.Single(dimensions.OfType<DimensionAngular3Pt>());
		Assert.Single(dimensions.OfType<DimensionDiameter>());
		Assert.Single(dimensions.OfType<DimensionRadius>());
		Assert.Equal(2, dimensions.OfType<DimensionOrdinate>().Count());

		Assert.All(dimensions, d => Assert.True(d.Block.IsAnonymous));

		DimensionLinear linear = dimensions.OfType<DimensionLinear>().First();
		Assert.Equal("LAYER1", linear.Layer.Name);
		Assert.Equal(360.3581, linear.DefinitionPoint.X, 6);
		Assert.Equal(44.291307, linear.DefinitionPoint.Y, 6);
		Assert.Equal(339.065951, linear.TextMiddlePoint.X, 6);
		Assert.Equal(34.454774, linear.TextMiddlePoint.Y, 6);
		Assert.Equal(330.289059, linear.FirstPoint.X, 6);
		Assert.Equal(364.487264, linear.SecondPoint.X, 6);

		Assert.True(dimensions.OfType<DimensionDiameter>().Single().IsTextUserDefinedLocation);
		Assert.Single(dimensions.OfType<DimensionOrdinate>(), d => d.IsOrdinateTypeX);
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void EntityProperties(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		List<Point> points = doc.ModelSpace.Entities.OfType<Point>().ToList();
		Assert.Equal(1.494404, points[0].Location.X, 6);
		Assert.Equal(1.491326, points[0].Location.Y, 6);
		Assert.True(points[0].Color.IsByLayer);
		Assert.Equal(LineType.ByLayerName, points[0].LineType.Name, ignoreCase: true);

		//The linetype table of these files lists neither ByLayer nor ByBlock
		Assert.True(points[1].Color.IsByBlock);
		Assert.Equal(LineType.ByBlockName, points[1].LineType.Name, ignoreCase: true);
		Assert.Equal(doc.LineTypes[LineType.ByBlockName], points[1].LineType);

		Assert.Equal("LAYER_LOCK", points[2].Layer.Name);
		Assert.Equal(new Color(2), points[2].Color);
		Assert.Equal(LineType.ContinuousName, points[2].LineType.Name, ignoreCase: true);

		Line line = doc.ModelSpace.Entities.OfType<Line>().First(l => l.LineType.Name == "ACAD_ISO02W100");
		Assert.Equal(new Color(3), line.Color);
		Assert.Equal(3.592534, line.StartPoint.X, 6);
		Assert.Equal(2.29771, line.StartPoint.Y, 6);
		Assert.Equal(6.863547, line.EndPoint.X, 6);
		Assert.Equal(2.29771, line.EndPoint.Y, 6);
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void ModelSpace(FileModel test)
	{
		CadDocument doc = this.getDocument(test);
		List<Entity> entities = doc.ModelSpace.Entities.ToList();

		Assert.Single(entities.OfType<Arc>());
		Assert.Equal(8, entities.Count(e => e.GetType() == typeof(Circle)));
		Assert.Equal(11, entities.OfType<Dimension>().Count());
		Assert.Single(entities.OfType<Face3D>());
		Assert.Equal(45, entities.OfType<Insert>().Count());
		Assert.Equal(28, entities.OfType<Line>().Count());
		Assert.Equal(6, entities.OfType<Point>().Count());
		Assert.Equal(21, entities.OfType<Polyline2D>().Count());
		Assert.Equal(4, entities.OfType<Polyline3D>().Count());
		Assert.Single(entities.OfType<PolyfaceMesh>());
		Assert.Single(entities.OfType<Solid>());
		Assert.Equal(29, entities.OfType<TextEntity>().Count());

		//The vertices belong to their polyline, they are not entities of the model space
		Assert.Empty(entities.OfType<Vertex>());
		Assert.Empty(entities.OfType<Seqend>());

		if (doc.Header.Version == ACadVersion.AC1006)
		{
			//R10 has neither shapes nor viewports
			Assert.Equal(156, entities.Count);
		}
		else
		{
			Assert.Single(entities.OfType<Shape>());
			Assert.Equal(2, entities.OfType<Viewport>().Count());
			Assert.Equal(159, entities.Count);
		}
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void Polylines(FileModel test)
	{
		CadDocument doc = this.getDocument(test);
		List<Entity> entities = doc.ModelSpace.Entities.ToList();

		//The flags are all that tells the polylines apart
		PolyfaceMesh mesh = entities.OfType<PolyfaceMesh>().Single();
		Assert.Equal(5, mesh.Vertices.Count);
		Assert.Equal(2, mesh.Faces.Count);
		Assert.Equal(213.692029, mesh.Vertices.First().Location.X, 6);
		Assert.Equal(2.252867, mesh.Vertices.First().Location.Y, 6);
		Assert.All(mesh.Faces, f => Assert.NotEqual(0, f.Index1));
		Assert.NotNull(mesh.Vertices.Seqend);

		Assert.All(entities.OfType<Polyline3D>(), p =>
		{
			Assert.NotEmpty(p.Vertices);
			Assert.All(p.Vertices, v => Assert.Equal(p, v.Owner));
			Assert.All(p.Vertices, v => Assert.Equal(p.Layer.Name, v.Layer.Name));
		});
		Assert.Contains(entities.OfType<Polyline3D>(), p => p.Vertices.Any(v => v.Location.Z != 0));

		Assert.All(entities.OfType<Polyline2D>(), p =>
		{
			Assert.True(p.Vertices.Count > 1);
			Assert.All(p.Vertices, v => Assert.Equal(doc, v.Document));
		});
		Assert.Contains(entities.OfType<Polyline2D>(), p => p.IsClosed);
		Assert.Contains(entities.OfType<Polyline2D>(), p => p.Vertices.Any(v => v.Bulge != 0));

		//Polylines inside a block
		Polyline2D inBlock = doc.BlockRecords["MY_BLOCK_V2"].Entities.OfType<Polyline2D>().Single();
		Assert.Equal(7, inBlock.Vertices.Count);
	}

	[Fact]
	public void R10Entities()
	{
		//Entities as R10 writes them: a 3DLINE, a polyline without flags and a polygon mesh
		string[] groups = new[]
		{
			"0", "SECTION", "2", "HEADER", "9", "$ACADVER", "1", "AC1006", "0", "ENDSEC",
			"0", "SECTION", "2", "ENTITIES",
			"0", "3DLINE", "8", "0", "10", "5.0", "20", "9.0", "30", "0.0", "11", "6.0", "21", "10.0", "31", "1.0",
			"0", "POLYLINE", "8", "0", "66", "1", "10", "0.0", "20", "0.0", "30", "2.5",
			"0", "VERTEX", "8", "0", "10", "5.0", "20", "7.0", "30", "0.0",
			"0", "VERTEX", "8", "0", "10", "6.0", "20", "8.0", "30", "0.0", "42", "0.5",
			"0", "SEQEND", "8", "0",
			"0", "POLYLINE", "8", "0", "66", "1", "10", "0.0", "20", "0.0", "30", "0.0", "71", "2", "72", "2", "70", "16",
			"0", "VERTEX", "8", "0", "10", "0.0", "20", "0.0", "30", "0.0", "70", "64",
			"0", "VERTEX", "8", "0", "10", "1.0", "20", "0.0", "30", "0.5", "70", "64",
			"0", "VERTEX", "8", "0", "10", "0.0", "20", "1.0", "30", "0.5", "70", "64",
			"0", "VERTEX", "8", "0", "10", "1.0", "20", "1.0", "30", "1.0", "70", "64",
			"0", "SEQEND", "8", "0",
			"0", "ENDSEC", "0", "EOF",
		};

		CadDocument doc;
		using (MemoryStream stream = new MemoryStream(Encoding.ASCII.GetBytes(string.Join("\r\n", groups) + "\r\n")))
		using (DxfReader reader = new DxfReader(stream, this.onNotification))
		{
			doc = reader.Read();
		}

		Assert.Equal(ACadVersion.AC1006, doc.Header.Version);
		Assert.Equal(3, doc.ModelSpace.Entities.Count);

		Line line = doc.ModelSpace.Entities.OfType<Line>().Single();
		Assert.Equal(new XYZ(5, 9, 0), line.StartPoint);
		Assert.Equal(new XYZ(6, 10, 1), line.EndPoint);

		Polyline2D polyline = doc.ModelSpace.Entities.OfType<Polyline2D>().Single();
		Assert.Equal(2.5, polyline.Elevation);
		Assert.Equal(2, polyline.Vertices.Count);
		Assert.Equal(new XYZ(6, 8, 0), polyline.Vertices.Last().Location);
		Assert.Equal(0.5, polyline.Vertices.Last().Bulge);
		Assert.NotNull(polyline.Vertices.Seqend);

		PolygonMesh mesh = doc.ModelSpace.Entities.OfType<PolygonMesh>().Single();
		Assert.Equal(2, mesh.MVertexCount);
		Assert.Equal(2, mesh.NVertexCount);
		Assert.Equal(4, mesh.Vertices.Count);
		Assert.Equal(new XYZ(1, 1, 1), mesh.Vertices.Last().Location);
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void Tables(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		Assert.Equal(21, doc.Layers.Count);
		Assert.Equal(new Color(65), doc.Layers["LAYER2"].Color);
		Assert.False(doc.Layers["LAYER_OFF"].IsOn);
		Assert.True(doc.Layers["LAYER_FREEZE"].Flags.HasFlag(LayerFlags.Frozen));
		Assert.True(doc.Layers["LAYER_LOCK"].Flags.HasFlag(LayerFlags.Locked));
		Assert.Equal("ACAD_ISO02W100", doc.Layers["LAYER_LT_DASH"].LineType.Name);

		LineType lineType = doc.LineTypes["ACAD_ISO02W100"];
		Assert.Equal("ISO dash __ __ __ __ __ __ __ __ __ __ __ __ __", lineType.Description);
		Assert.Equal(new[] { 12.0, -3.0 }, lineType.Segments.Select(s => s.Length));
		Assert.Equal(15, lineType.PatternLength);

		Assert.True(doc.LineTypes.Contains(LineType.ByLayerName));
		Assert.True(doc.LineTypes.Contains(LineType.ByBlockName));

		Assert.Equal(7.5, doc.TextStyles["CUSTOM_TEXT_STYLE"].LastHeight);
		//Four text styles and the two shape files
		Assert.Equal(6, doc.TextStyles.Count);
		Assert.Equal(2, doc.TextStyles.Count(s => s.IsShapeFile));

		View view = doc.Views["VIEW_CUSTOM"];
		Assert.Equal(106.915893, view.Height, 6);
		Assert.Equal(234.122393, view.Width, 6);
		Assert.Equal(65.697589, view.Center.X, 6);
		Assert.Equal(15.930092, view.Center.Y, 6);
		Assert.Equal(XYZ.AxisZ, view.Direction);
		Assert.Equal(50, view.LensLength);

		Assert.Equal(50, doc.VPorts[VPort.DefaultName].LensLength);

		Assert.Equal(test.FileVersion, doc.Header.Version);
	}

	[Theory]
	[MemberData(nameof(PreR13DxfFilePaths))]
	public void Text(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		TextEntity text = doc.ModelSpace.Entities.OfType<TextEntity>().First();
		Assert.Equal("Hello this is a single line text", text.Value);
		Assert.Equal(147.819447, text.InsertPoint.X, 6);
		Assert.Equal(2.854975, text.InsertPoint.Y, 6);
		Assert.Equal(1, text.Height);
		Assert.Equal(TextHorizontalAlignment.Left, text.HorizontalAlignment);
		Assert.Equal("CUSTOM_TEXT_STYLE", text.Style.Name);
	}
}
