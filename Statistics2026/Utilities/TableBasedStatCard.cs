using System;
using System.Collections.Generic;
using System.Linq;

namespace Statistics2026.Utilities
{
    public class TableBasedStatCardRow
    {
        public string Name { get; private set; } = string.Empty;

        private List<object>? _values = null;
        public List<object>? Values 
        { 
            get => _values;
            set
            {
                _values = value;
                for( int ii = 0; ii < _values?.Count; ++ii )
                {
                    if( _values[ ii ] == null )
                    {
                        _values[ ii ] = string.Empty;
                    }
                }
            }
        }
        public bool isClickable { get; set; } = false;

        public TableBasedStatCardRow( string name, List<object>? values, bool isClickable )
        {
            Name = name;
            Values = values;
            this.isClickable = isClickable;
        }

        public string ToString( int depth = 0, int numColumns = 0, StatCard.EAlignment keyColAlignment = StatCard.EAlignment.eLeft, Dictionary<int, StatCard.EAlignment>? columnAlignment = null, bool showCategory = true, Func<int, string, List<string>>? classesForValueFunc = null )
        {
            string rowText = "<tr ";
            List<string> classArray = [];
            classArray.Add( "statCard-stats-number" ); 
            if( isClickable )
            {
                classArray.Add( "clickable-row" );
            }

            rowText += $"class=\"{string.Join( " ", classArray )}\" ";
            rowText += $"{StatCard.GetStyleString()}>";

            string retVal = HelperFuncs.addToHtml( depth++, rowText );
            if( showCategory )
            {
                string td = Name;
                if( isClickable )
                {
                    td = $"<span class=\"row-toggle\">▶</span> {Name}";
                    keyColAlignment = StatCard.EAlignment.eLeft;
                }

                retVal += HelperFuncs.addToHtml( depth++, $"<td {StatCard.GetStyleString( keyColAlignment )}>" );
                retVal += HelperFuncs.addToHtml( depth, td );
                retVal += HelperFuncs.addToHtml( --depth, $"</td>" );
            }

            if( Values != null )
            {
                for( int ii = 0; ii < Values.Count(); ++ii )
                {
                    string valueString = Values[ ii ]?.ToString() ?? string.Empty;
                    string td = valueString;

                    string style = GetStyleString( ii, columnAlignment );
                    if( !showCategory && ( Values.Count == 1 ) && ( ii == 0 ) && isClickable )
                    {
                        td = $"<span class=\"row-toggle\">▶</span>{td}";
                        style = StatCard.GetStyleString( StatCard.EAlignment.eLeft );
                    }

                    string colSpan = "colSpan=\"1\"";
                    if( Values.Count() != numColumns )
                    {
                        colSpan = $"colSpan=\"{numColumns}\"";
                    }

                    string classes = string.Empty;
                    if( classesForValueFunc != null )
                    {
                        classArray = classesForValueFunc( ii, valueString );
                        classArray.Add( "statCard-stats-number" );
                        if( classArray.Count != 0 )
                        {
                            classes = $"class=\"{string.Join( " ", classArray )}\"";
                        }
                    }

                    retVal += HelperFuncs.addToHtml( depth, $"<td {classes} {colSpan} {style}>{td}</td>" );
                }
            }

            retVal += HelperFuncs.addToHtml( --depth, "</tr>" );

            return retVal;
        }

        public string GetStyleString( int columnNumber, Dictionary<int, StatCard.EAlignment>? columnAlignment )
        {
            StatCard.EAlignment colAlign = StatCard.EAlignment.eUnset;
            if( columnAlignment != null )
            {
                if ( columnAlignment.ContainsKey( columnNumber ) )
                    colAlign = columnAlignment[ columnNumber ];
            }
            return StatCard.GetStyleString( colAlign );
        }

        public override string ToString()
        {
            return ToString( 0 );
        }
    }

    public class TableBasedStatCard : StatCard
    {
        private readonly List<TableBasedStatCardRow> Rows;
        private readonly Dictionary<int, StatCard.EAlignment> _columnAlignment = [];
        private Func<int, string, List<string>>? _classesForColumnFunc = null;
        private StatCard.EAlignment _keyColumnAlignment = EAlignment.eLeft;
        public override bool IsEmpty() { return Rows == null || Rows.Count == 0; }
        public bool ShowCategory { get; set; } = true;
        public int? ColumnCount { get; private set; } = null;
        public TableBasedStatCard()
            : base()
        {
            Rows = [];
        }

        public TableBasedStatCard( string title, string helpText, List<HeaderDef> headers, EStatCardStyle size = EStatCardStyle.eDetailed )
            : base( title, helpText, size )
        {
            Rows = [];
            Headers = [ headers ];
        }

        public TableBasedStatCard( string title, string helpText, List<List<HeaderDef>> headers, EStatCardStyle size = EStatCardStyle.eDetailed )
            : base( title, helpText, size )
        {
            Rows = [];
            Headers = headers;
        }

        public TableBasedStatCard( string title, string helpText, List<string> headers, EStatCardStyle size = EStatCardStyle.eDetailed )
            : base( title, helpText, size )
        {
            Rows = [];
            List<HeaderDef> tmp = [];
            foreach( string curr in headers )
                tmp.Add( new HeaderDef( curr ) );
            Headers = [ tmp ];
        }

        public TableBasedStatCard( string title, string helpText, List<List<string>> headers, EStatCardStyle size = EStatCardStyle.eDetailed )
            : base( title, helpText, size )
        {
            Rows = [];

            Headers = [];
            foreach( List<string> currRow in headers )
            {
                List<HeaderDef> tmp = [];
                foreach( string curr in currRow )
                    tmp.Add( new HeaderDef( curr ) );
                Headers.Add( tmp );
            }
        }

        public override bool ShowHeaderColumn( int columnNum )
        {
            return ShowCategory || ( columnNum != 0 );
        }

        public void SetDataColumnAlignment( int columnNum, StatCard.EAlignment alignment )
        {
            _columnAlignment[ columnNum ] = alignment;
        }

        public void SetClassForColumnFunc( Func<int, string, List<string>> classesForColumnFunc )
        {
            _classesForColumnFunc = classesForColumnFunc;
        }

        public void SetKeyColumnAlignment( StatCard.EAlignment alignment )
        {
            _keyColumnAlignment = alignment;
        }

        private int findRow( string name )
        {
            for( int i = 0; i < Rows.Count; i++ )
            {
                if( Rows[ i ].Name == name )
                    return i;
            }

            return -1;
        }

        public void addRow( string category, List<object> values, bool clickable = false )
        {
            int currRow = findRow( category );
            TableBasedStatCardRow row;
            if( currRow == -1 )
            {
                row = new TableBasedStatCardRow( category, null, clickable );
                Rows.Add( row );
                currRow = Rows.Count - 1;
            }
            else
            {
                row = Rows[ currRow ];
            }

            row.Values = values;
            row.isClickable = clickable;
            Rows[ currRow ] = row;

            UpdateColumnCount();
        }

        private void UpdateColumnCount()
        {
            for( int ii = 0; ii < Rows.Count; ++ii )
            {
                if( Rows[ ii ].isClickable )
                    continue;
                if( Rows[ ii ].Values == null )
                    continue;

                if( ColumnCount == null )
                {
                    ColumnCount = Rows[ ii ].Values!.Count;
                }
                else
                {
                    if( ColumnCount != Rows[ ii ].Values!.Count )
                        throw new Exception( "Invalid number of columns" );
                }
            }
        }

        public override StatCard.EAlignment alignmentForColumn( int column )
        {
            return StatCard.GetAlignmentForColumn( column, _columnAlignment );
        }

        public override bool IsClickableTable()
        {
            foreach( TableBasedStatCardRow row in Rows )
            {
                if( row.isClickable )
                    return true;
            }

            return false;
        }

        public override bool DataIsTable() { return true; }
        public override string GetDataString( int depth = 0 )
        {
            List<TableBasedStatCardRow> valuesToUse = Rows;
            if( SortByKey )
            {
                valuesToUse = valuesToUse.OrderBy( row => row.Name ).ToList();
            }

            string retVal = string.Empty;
            bool inClickableGroup = false;

            foreach( TableBasedStatCardRow row in valuesToUse )
            {
                if( row.isClickable && inClickableGroup )
                {
                    retVal += HelperFuncs.addToHtml( --depth, "</table>" );
                    retVal += HelperFuncs.addToHtml( --depth, "</div>" );
                    retVal += HelperFuncs.addToHtml( --depth, "</td>" );
                    retVal += HelperFuncs.addToHtml( --depth, "</tr>" );
                }

                retVal += row.ToString( depth, ColumnCount ?? 0, _keyColumnAlignment, _columnAlignment, ShowCategory, _classesForColumnFunc );

                if( row.isClickable )
                {
                    retVal += HelperFuncs.addToHtml( depth++, "<tr class=\"detail-row\">" );
                    retVal += HelperFuncs.addToHtml( depth++, $"<td colspan=\"{ColumnCount}\">" );
                    retVal += HelperFuncs.addToHtml( depth++, "<div class=\"detail-content\">" );
                    retVal += HelperFuncs.addToHtml( depth++, "<table style=\"width: 100%; border-collapse: collapse;\">" );
                    retVal += AddHeader( depth, true );

                    inClickableGroup = true;
                }
            }

            if( inClickableGroup )
            {
                retVal += HelperFuncs.addToHtml( --depth, "</table>" );
                retVal += HelperFuncs.addToHtml( --depth, "</div>" );
                retVal += HelperFuncs.addToHtml( --depth, "</td>" );
                retVal += HelperFuncs.addToHtml( --depth, "</tr>" );
            }

            return retVal;
        }
    }
}