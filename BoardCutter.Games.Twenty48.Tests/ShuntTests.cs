using BoardCutter.Core;

namespace BoardCutter.Games.Twenty48.Tests;

[Trait("Category", "UnitTests")]
public class ShuntTests
{
    public static IEnumerable<object[]> GetShuntCellUpData()
    {
        return
        [
            // @formatter:off
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 3), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)}
                },
                true,
                0
            ],
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 3), false, false,false)},
                    {2, new NumberCell(2, 2, new Point2D(0, 2), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, true,false)},
                    {2, new NumberCell(2, 2, new Point2D(0, 0), false, true,false)},
                    {3, new NumberCell(3, 4, new Point2D(0, 0), true, false, true)}
                },
                true,
                4
            ]
            // @formatter:on
        ];
    }

    [Theory]
    [MemberData(nameof(GetShuntCellUpData))]
    public void CellShuntUp_Succeed(
        Dictionary<int, NumberCell> inputGrid,
        int gridSize,
        Dictionary<int, NumberCell> expectedGrid,
        bool expectedHasChanged,
        int expectedScoreIncrement)
    {
        (bool actualHasChanged, int actualScoreIncrement) = Twenty48Rules.ShuntUp(
            inputGrid,
            gridSize);

        Assert.Equivalent(expectedGrid, inputGrid);
        Assert.Equal(expectedHasChanged, actualHasChanged);
        Assert.Equal(expectedScoreIncrement, actualScoreIncrement);
    }

    public static IEnumerable<object[]> GetShuntCellDownData()
    {
        return
        [
            // @formatter:off
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 3), false, false,false)}
                },
                true,
                0
            ],
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 1), false, false,false)},
                    {2, new NumberCell(2, 2, new Point2D(0, 2), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 3), false, true,false)},
                    {2, new NumberCell(2, 2,new Point2D( 0, 3), false, true,false)},
                    {3, new NumberCell(3, 4,new Point2D( 0, 3), true, false, true)}
                },
                true,
                4
            ]
            // @formatter:on
        ];
    }

    [Theory]
    [MemberData(nameof(GetShuntCellDownData))]
    public void CellShuntDown_Succeed(
        Dictionary<int, NumberCell> inputGrid,
        int gridSize,
        Dictionary<int, NumberCell> expectedGrid,
        bool expectedHasChanged,
        int expectedScoreIncrement)
    {
        (bool actualHasChanged, int actualScoreIncrement) = Twenty48Rules.ShuntDown(
            inputGrid,
            gridSize);

        Assert.Equivalent(expectedGrid, inputGrid);
        Assert.Equal(expectedHasChanged, actualHasChanged);
        Assert.Equal(expectedScoreIncrement, actualScoreIncrement);
    }

    public static IEnumerable<object[]> GetShuntCellLeftData()
    {
        return
        [
            // @formatter:off
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(3, 0), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)}
                },
                true,
                0
            ],
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(3, 0), false, false,false)},
                    {2, new NumberCell(2, 2, new Point2D(2, 0), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, true,false)},
                    {2, new NumberCell(2, 2, new Point2D(0, 0), false, true,false)},
                    {3, new NumberCell(3, 4, new Point2D(0, 0), true, false, true)}
                },
                true,
                4
            ]
            // @formatter:on
        ];
    }

    [Theory]
    [MemberData(nameof(GetShuntCellLeftData))]
    public void CellShuntLeft_Succeed(
        Dictionary<int, NumberCell> inputGrid,
        int gridSize,
        Dictionary<int, NumberCell> expectedGrid,
        bool expectedHasChanged,
        int expectedScoreIncrement)
    {
        (bool actualHasChanged, int actualScoreIncrement) = Twenty48Rules.ShuntLeft(
            inputGrid,
            gridSize);

        Assert.Equivalent(expectedGrid, inputGrid);
        Assert.Equal(expectedHasChanged, actualHasChanged);
        Assert.Equal(expectedScoreIncrement, actualScoreIncrement);
    }

    public static IEnumerable<object[]> GetShuntCellRightData()
    {
        return
        [
            // @formatter:off
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(3, 0), false, false,false)}
                },
                true,
                0
            ],
            [
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)},
                    {2, new NumberCell(2, 2, new Point2D(1, 0), false, false,false)}
                },
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(3, 0), false, true,false)},
                    {2, new NumberCell(2, 2, new Point2D(3, 0), false, true,false)},
                    {3, new NumberCell(3, 4, new Point2D(3, 0), true, false, true)}
                },
                true,
                4
            ]
            // @formatter:on
        ];
    }

    [Theory]
    [MemberData(nameof(GetShuntCellRightData))]
    public void CellShuntRight_Succeed(
        Dictionary<int, NumberCell> inputGrid,
        int gridSize,
        Dictionary<int, NumberCell> expectedGrid,
        bool expectedHasChanged,
        int expectedScoreIncrement)
    {
        (bool actualHasChanged, int actualScoreIncrement) = Twenty48Rules.ShuntRight(
            inputGrid,
            gridSize);

        Assert.Equivalent(expectedGrid, inputGrid);
        Assert.Equal(expectedHasChanged, actualHasChanged);
        Assert.Equal(expectedScoreIncrement, actualScoreIncrement);
    }

    public static IEnumerable<object[]> GetShuntCellData()
    {
        return
        [
            // @formatter:off
            [
                1,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)}
                },
                1,
                0,
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(3, 0), false, false,false)}
                },
                true,
                0
            ],
            [
                1,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(0, 0), false, false,false)},
                    {2, new NumberCell(2, 2, new Point2D(3, 0), false, false,false)}
                },
                1,
                0,
                4,
                new Dictionary<int, NumberCell>
                { 
                    {1, new NumberCell(1, 2, new Point2D(3, 0), false, true,false)},
                    {2, new NumberCell(2, 2, new Point2D(3, 0), false, true,false)},
                    {3, new NumberCell(3, 4, new Point2D(3, 0), true, false, true)}
                },
                true,
                4
            ]
            // @formatter:on
        ];
    }

    [Theory]
    [MemberData(nameof(GetShuntCellData))]
    public void CellShunt_Succeeds(
        int cellId,
        Dictionary<int, NumberCell> inputGrid,
        int xInc,
        int yInc,
        int gridSize,
        Dictionary<int, NumberCell> expectedGrid,
        bool expectedHasChanged,
        int expectedScoreIncrement)
    {
        (bool actualHasChanged, int actualScoreIncrement) = Twenty48Rules.ShuntCell(
            cellId,
            inputGrid,
            xInc,
            yInc,
            gridSize);

        Assert.Equivalent(expectedGrid, inputGrid);
        Assert.Equal(expectedHasChanged, actualHasChanged);
        Assert.Equal(expectedScoreIncrement, actualScoreIncrement);
    }
}