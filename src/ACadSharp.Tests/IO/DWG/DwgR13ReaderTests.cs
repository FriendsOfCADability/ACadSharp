using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tests.TestModels;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

public class DwgR13ReaderTests : CadReaderTestsBase<DwgReader>
{
	public static TheoryData<FileModel> R13DwgFilePaths { get; } = new();

	static DwgR13ReaderTests()
	{
		loadSamples("", "_AC1012", "dwg", R13DwgFilePaths);
	}

	public DwgR13ReaderTests(ITestOutputHelper output) : base(output)
	{
	}

	[Theory]
	[MemberData(nameof(R13DwgFilePaths))]
	public void ModelSpace(FileModel test)
	{
		CadDocument doc = this.getDocument(test);
		List<Entity> entities = doc.ModelSpace.Entities.ToList();

		//The entities of a block are linked one to the next, an entity that cannot be read cuts off the ones after it
		Assert.Equal(163, entities.Count);
		Assert.Single(entities.OfType<Arc>());
		Assert.Equal(26, entities.OfType<Line>().Count());
		Assert.Equal(5, entities.OfType<MText>().Count());
		Assert.Equal(2, entities.OfType<TableEntity>().Count());

		//R13 has no lightweight polylines, the sample has them as 2D polylines
		Assert.Empty(entities.OfType<LwPolyline>());
		Assert.Equal(21, entities.OfType<Polyline2D>().Count());

		//R13 has neither hatches nor multileaders, the sample has them as block references
		Assert.Empty(entities.OfType<Hatch>());
		Assert.Empty(entities.OfType<MultiLeader>());
		Assert.Equal(21, entities.OfType<Insert>().Count(i => i.Block.Name.StartsWith("*X")));
	}

	[Theory]
	[MemberData(nameof(R13DwgFilePaths))]
	public void Polyline(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		Polyline2D polyline = doc.GetCadObject<Polyline2D>(0x2E2);

		Assert.False(polyline.IsClosed);
		Assert.Equal(5, polyline.Vertices.Count);
		Assert.Equal(12.140516, polyline.Vertices.First().Location.X, 6);
		Assert.Equal(1.379831, polyline.Vertices.First().Location.Y, 6);
		Assert.Equal(12.914495, polyline.Vertices.Last().Location.X, 6);
		Assert.Equal(2.77189, polyline.Vertices.Last().Location.Y, 6);
	}

	[Theory]
	[MemberData(nameof(R13DwgFilePaths))]
	public void TableVirtualEdges(FileModel test)
	{
		CadDocument doc = this.getDocument(test);

		TableEntity table = doc.GetCadObject<TableEntity>(0x528);

		Assert.Equal(7, table.Rows.Count);
		Assert.Equal(3, table.Columns.Count);

		//The merged cells have virtual edges, which store no border overrides
		Assert.Contains(table.Rows.SelectMany(r => r.Cells), c => c.VirtualEdgeFlag != 0);

		Assert.Equal("Table sample", table.GetCell(0, 0).Content.CadValue.Value);
		Assert.Equal("cell text", table.GetCell(6, 2).Content.CadValue.Value);
	}
}
