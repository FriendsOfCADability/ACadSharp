using ACadSharp.Entities;
using ACadSharp.IO;
using ACadSharp.Tables;
using ACadSharp.Tables.Collections;
using ACadSharp.Tests.TestModels;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace ACadSharp.Tests.IO.DWG;

/// <summary>
/// The R13 sample is the R14 one saved as R13: the handles are the same, what R13 does not have
/// is replaced by something it has. The R14 sample is therefore the reference for the R13 one.
/// </summary>
public class DwgR13ReaderTests : IOTestsBase
{
	public DwgR13ReaderTests(ITestOutputHelper output) : base(output)
	{
	}

	[Fact]
	public void BlockEntities()
	{
		CadDocument r13 = this.read(ACadVersion.AC1012);
		CadDocument r14 = this.read(ACadVersion.AC1014);

		foreach (BlockRecord expected in r14.BlockRecords.Where(b => !b.IsAnonymous || b.Name.StartsWith("*D")))
		{
			//The dynamic block is not a block of R13
			if (!r13.BlockRecords.TryGetValue(expected.Name, out BlockRecord block))
			{
				Assert.Equal("my-dynamic-block", expected.Name);
				continue;
			}

			Assert.Equal(expected.Entities.Select(e => e.Handle), block.Entities.Select(e => e.Handle));
			Assert.Equal(expected.Entities.Select(e => this.typeInR13(e)), block.Entities.Select(e => e.GetType()));
		}
	}

	[Fact]
	public void ModelSpace()
	{
		CadDocument r13 = this.read(ACadVersion.AC1012);
		CadDocument r14 = this.read(ACadVersion.AC1014);

		List<Entity> entities = r13.ModelSpace.Entities.ToList();
		List<Entity> expected = r14.ModelSpace.Entities.ToList();

		//The entities of a block are linked one to the next, an entity that cannot be read cuts off the ones after it
		Assert.Equal(163, entities.Count);
		Assert.Equal(expected.Select(e => e.Handle), entities.Select(e => e.Handle));
		Assert.Equal(expected.Select(e => this.typeInR13(e)), entities.Select(e => e.GetType()));

		Assert.Equal(expected.Select(e => e.Layer.Name), entities.Select(e => e.Layer.Name));
		Assert.Equal(expected.Select(e => e.LineType.Name), entities.Select(e => e.LineType.Name));
		Assert.Equal(expected.Select(e => e.Color), entities.Select(e => e.Color));
	}

	[Fact]
	public void Polylines()
	{
		CadDocument r13 = this.read(ACadVersion.AC1012);
		CadDocument r14 = this.read(ACadVersion.AC1014);

		//R13 has no lightweight polyline
		foreach (LwPolyline expected in r14.ModelSpace.Entities.OfType<LwPolyline>())
		{
			Polyline2D polyline = r13.GetCadObject<Polyline2D>(expected.Handle);

			Assert.Equal(expected.IsClosed, polyline.IsClosed);
			Assert.Equal(expected.Vertices.Count, polyline.Vertices.Count);
			for (int i = 0; i < expected.Vertices.Count; i++)
			{
				Assert.Equal(expected.Vertices[i].Location.X, polyline.Vertices[i].Location.X, 6);
				Assert.Equal(expected.Vertices[i].Location.Y, polyline.Vertices[i].Location.Y, 6);
				Assert.Equal(expected.Vertices[i].Bulge, polyline.Vertices[i].Bulge, 6);
			}
		}
	}

	[Fact]
	public void TableEntities()
	{
		CadDocument r13 = this.read(ACadVersion.AC1012);
		CadDocument r14 = this.read(ACadVersion.AC1014);

		List<TableEntity> expected = r14.ModelSpace.Entities.OfType<TableEntity>().ToList();
		Assert.Equal(2, expected.Count);

		foreach (TableEntity table in expected)
		{
			TableEntity actual = r13.GetCadObject<TableEntity>(table.Handle);

			Assert.Equal(table.InsertPoint, actual.InsertPoint);
			Assert.Equal(table.Rows.Select(r => r.Height), actual.Rows.Select(r => r.Height));
			Assert.Equal(table.Columns.Select(c => c.Width), actual.Columns.Select(c => c.Width));
			Assert.Equal(
				table.Rows.SelectMany(r => r.Cells).Select(c => c.Type),
				actual.Rows.SelectMany(r => r.Cells).Select(c => c.Type));
			Assert.Equal(table.Block.Name, actual.Block.Name);
		}

		//The cells of this table have virtual edges in the R13 sample, which store no border overrides
		TableEntity merged = r13.GetCadObject<TableEntity>(0x528);
		Assert.Contains(merged.Rows.SelectMany(r => r.Cells), c => c.VirtualEdgeFlag != 0);
		Assert.Equal(
			r14.GetCadObject<TableEntity>(0x528).Rows.SelectMany(r => r.Cells).Select(c => this.cellText(c)),
			merged.Rows.SelectMany(r => r.Cells).Select(c => this.cellText(c)));
		Assert.Equal("Table sample", this.cellText(merged.Rows[0].Cells[0]));
		Assert.Equal("cell text", this.cellText(merged.Rows[6].Cells[2]));

		//The two samples were not written by the same program and format the values of this table differently
		TableEntity values = r13.GetCadObject<TableEntity>(0xA35);
		Assert.Equal(
			new[] { "A2 cell", "This is my content", "CELL FORMAT 1" },
			values.Rows[1].Cells.Take(3).Select(c => this.cellText(c)));
		Assert.Equal("MY_BLOCK", Assert.IsType<BlockRecord>(values.Rows[1].Cells[3].Contents.Single().CadValue.Value).Name);
		Assert.Equal(new[] { "0.500000", "60" }, values.Rows[2].Cells.Take(2).Select(c => this.cellText(c)));
		Assert.Equal(new[] { "35.00%", "$100.00" }, values.Rows[3].Cells.Take(2).Select(c => this.cellText(c)));
	}

	[Fact]
	public void Tables()
	{
		CadDocument r13 = this.read(ACadVersion.AC1012);
		CadDocument r14 = this.read(ACadVersion.AC1014);

		Assert.Equal(ACadVersion.AC1012, r13.Header.Version);

		Assert.Equal(this.entries(r14.Layers), this.entries(r13.Layers));
		Assert.Equal(this.entries(r14.LineTypes), this.entries(r13.LineTypes));
		Assert.Equal(this.entries(r14.TextStyles), this.entries(r13.TextStyles));
		Assert.Equal(this.entries(r14.DimensionStyles), this.entries(r13.DimensionStyles));
		//The names of the applications are upper case and cut off after 26 characters in the R13 sample
		Assert.Equal(
			r14.AppIds.Select(a => a.Name.ToUpperInvariant()).Select(n => n.Substring(0, System.Math.Min(n.Length, 26))).OrderBy(n => n, System.StringComparer.Ordinal),
			this.entries(r13.AppIds));
		Assert.Equal(this.entries(r14.Views), this.entries(r13.Views));
		Assert.Equal(this.entries(r14.VPorts), this.entries(r13.VPorts));

		Assert.Equal(
			r14.Layers.Select(l => (l.Color, l.LineType.Name, l.Flags)),
			r13.Layers.Select(l => (l.Color, l.LineType.Name, l.Flags)));
	}

	private string cellText(TableEntity.Cell cell)
	{
		return string.Join("|", cell.Contents.Select(c => c.CadValue.Value?.ToString()));
	}

	private IEnumerable<string> entries<T>(Table<T> table)
		where T : TableEntry
	{
		//Not the handles: the layers of the external reference have other ones in the R13 sample
		return table.Select(e => e.Name).OrderBy(n => n, System.StringComparer.Ordinal);
	}

	private CadDocument read(ACadVersion version)
	{
		string path = Path.Combine(TestVariables.SamplesFolder, $"sample_{version}.dwg");
		using (DwgReader reader = new DwgReader(path, this.onNotification))
		{
			return reader.Read();
		}
	}

	private System.Type typeInR13(Entity entity)
	{
		switch (entity)
		{
			//R13 has no lightweight polyline
			case LwPolyline:
				return typeof(Polyline2D);
			//Hatches came with R14, multileaders much later: both are saved as a reference to an anonymous block
			case Hatch:
			case MultiLeader:
				return typeof(Insert);
			default:
				return entity.GetType();
		}
	}
}
