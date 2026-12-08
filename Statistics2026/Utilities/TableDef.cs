using ServiceStack;
using SQLitePCL.pretty;
using Statistics2026.Data;
using System.Xml.Linq;

namespace Statistics2026.Utilities
{
    public class TableColDef
    {
        public TableColDef( string columnName, string columnType, bool notNull, bool isPrimaryIndex = false, string defaultValue = "" )
        {
            if( columnName == null || columnName == string.Empty )
                throw new ArgumentException( "TableColDef: Must define the column name" );
            if( columnType == null || columnType == string.Empty )
                throw new ArgumentException( "TableColDef: Must define the column type" );

            Name = columnName;
            Type = columnType;
            NotNull = notNull;
            IsPrimaryIndex = isPrimaryIndex;
            DefaultValue = defaultValue;
        }

        public bool TypeChanged( string? otherType )
        {
            return ( ( Type ?? string.Empty ) != ( otherType ?? string.Empty ) );
        }

        public bool DefaultValueChanged( string? otherDefaultValue )
        {
            return ( ( DefaultValue ?? string.Empty ) != ( otherDefaultValue ?? string.Empty ) );
        }

        public bool ColumnCausesRebuild( HelperFuncs.ColumnInfo? colInfo )
        {
            if( colInfo == null )
                return true;
            if( colInfo.IsPrimaryKey != IsPrimaryIndex )
                return true;
            if( TypeChanged( colInfo.Type ) )
                return true;
            return false;
        }

        public bool NeedsAltering( HelperFuncs.ColumnInfo? colInfo )
        {
            string why = string.Empty;
            return NeedsAltering( colInfo, ref why );
        }

        public bool NeedsAltering( HelperFuncs.ColumnInfo? colInfo, ref string why )
        {
            if( colInfo == null )
                return true;
            List<string> whyList = [];

            // does not check pk change or type change as they require rebuilding
            if( colInfo.NotNull != NotNull )
            {
                whyList.Add( $"NotNull changed from {NotNull} to {colInfo.NotNull}" );
            }
            if( DefaultValueChanged( colInfo.DefaultValue ) )
            {
                whyList.Add( $"DefaultValue changed from {( DefaultValue ?? string.Empty )} to {( colInfo.DefaultValue ?? string.Empty )}" );
            }
            why = whyList.Join( ", " );
            return whyList.Count > 0;
        }

        public static string getIndexName( string tableName, string columnName )
        {
            return $"idx_{tableName}_{columnName}";
        }

        private string getIndexName( string tableName )
        {
            return getIndexName( tableName, Name );
        }

        public string createIndex( string tableName )
        {
            string idxName = getIndexName( tableName );
            string sql = $"CREATE INDEX IF NOT EXISTS {idxName} on {tableName} ({Name});";
            return sql;
        }

        public List<SQLCmdDef> AlterCmds( TableDef tableDef, HelperFuncs.ColumnInfo? colInfo )
        {
            var retVal = new List<SQLCmdDef>();
            if( DeprecatedColumn )
            {
                string idxName = getIndexName( tableDef.Name );
                retVal.Add( new SQLCmdDef( $"DROP INDEX IF EXISTS {idxName}", true ) );
                retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} DROP COLUMN {Name}", true ) );
            }
            else if( FormerColumnName != null )
            {
                retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} RENAME COLUMN {FormerColumnName} TO {Name}", true ) );
            }
            else
            {
                // if colInfo doesnt exist, previously it would have been created in the createTable() call, so no need to add an alter command for it
                if( colInfo == null )
                {
                    retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} ADD COLUMN {ToString( false )}", false ) );
                }
                else if( colInfo != null && NeedsAltering( colInfo ) )
                {
                    if( colInfo.NotNull != NotNull )
                        retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} ALTER COLUMN {ToString( true )}", true ) );
                    
                    if( DefaultValueChanged( colInfo.DefaultValue ) )
                    {
                        retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} RENAME COLUMN {Name} TO {Name}_OLD", true ) );
                        retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} ADD COLUMN {ToString( false )}", true ) );
                        retVal.Add( new SQLCmdDef( $"UPDATE TABLE {tableDef.Name} SET COLUMN {Name}={Name}_OLD", true ) );
                        retVal.Add( new SQLCmdDef( $"DROP INDEX IF EXISTS {getIndexName( tableDef.Name )}", true ) );
                        if ( tableDef.CompositeIndex != null && tableDef.CompositeIndex.Contains( Name ) )
                        {
                            retVal.Add( new SQLCmdDef( $"DROP INDEX IF EXISTS {tableDef.Name}_CompositeIndex", true ) );
                        }

                        retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableDef.Name} DROP COLUMN {Name}_OLD", true ) );
                    }
                }
            }

            return retVal;
        }

        public string ToString( bool alter )
        {
            string retVal = $"{Name} ";
            if( !alter )
            {
                retVal += Type;

                if( DefaultValue != null && DefaultValue != string.Empty )
                {
                    retVal += $" DEFAULT '{DefaultValue}'";
                }
                if( NotNull )
                    retVal += " NOT NULL";
            }
            else
            {
                if( NotNull )
                    retVal += " SET NOT NULL";
                else
                    retVal += " DROP NOT NULL";
            }

            if( !alter && IsPrimaryIndex )
                retVal += " PRIMARY KEY";
            return retVal;
        }
        public override string ToString()
        {
            return ToString( false );
        }

        public TableColDef( TableColDef other )
        {
            Name = other.Name;
            Type = other.Type;
            NotNull = other.NotNull;
            IsPrimaryIndex = other.IsPrimaryIndex;
            DeprecatedColumn = other.DeprecatedColumn;
            FormerColumnName = other.FormerColumnName ?? null;
            DefaultValue = other.DefaultValue ?? null;

        }

        public string Name { get; private set; } = string.Empty;
        public string Type { get; private set; } = string.Empty;
        public bool NotNull { get; private set; } = false;
        public bool IsPrimaryIndex { get; private set; } = false;
        public bool DeprecatedColumn { get; set; } = false;
        public string? FormerColumnName { get; set; } = null;
        public string? DefaultValue { get; private set; } = null;
    }

    public class TableDef
    {
        public enum EAction
        {
            eRecreate, // drops first then recreates
            eCreate,   // only calls create
            eDrop,      // only drops the table and indexes
            eClear,      // deletes all from table
            eInsertNoConflict,
            eInsertUpdateOnConflict
        }

        public TableDef( string name, List<TableColDef> cols, List<string>? indexes = null )
        {
            Name = name;
            if( Name == null || Name == string.Empty )
                throw new ArgumentException( "TableDef: Must define the table name" );
            Columns = cols;
            if( Columns.Count() == 0 )
                throw new ArgumentException( "TableDef: Must define columns" );

            if( indexes == null )
            {
                Indexes = [];
                Columns.ForEach( col =>
                {
                    if( !col.IsPrimaryIndex )
                        Indexes.Add( col.Name );
                } );

            }
            else
            {
                Indexes = indexes;
            }
        }

        private List<SQLCmdDef> createTable( Dictionary<string, HelperFuncs.ColumnInfo>? currentColumns )
        {
            string tableName = Name;
            string sql = $"CREATE TABLE IF NOT EXISTS {tableName} (\n";
            bool first = true;
            foreach( TableColDef col in Columns )
            {
                if( col.DeprecatedColumn )
                    continue;
                //if (!col.IsPrimaryIndex)
                //    continue;

                if( first )
                    sql += "      ";
                else
                    sql += "    , ";

                first = false;
                sql += col.ToString() + "\n";
            }

            sql += ");";

            List<SQLCmdDef> retVal = [ new( sql ) ];

            Columns.ForEach( column =>
            {
                HelperFuncs.ColumnInfo? colInfo = null;
                if( currentColumns != null )
                {
                    currentColumns.TryGetValue( column.Name, out colInfo );
                }
                retVal.AddRange( column.AlterCmds( this, colInfo ) );
            }
            );

            Indexes?.ForEach( columnName =>
                {
                    if( columnName == null || columnName == string.Empty )
                        return;

                    TableColDef? column = null;
                    foreach( TableColDef col in Columns )
                    {
                        if( col.Name == columnName )
                        {
                            column = col;
                            break;
                        }
                    }

                    if( column == null )
                        throw new Exception( $"Index's column '{columnName}' does not exist" );

                    if( column.DeprecatedColumn )
                        return;

                    retVal.Add( new SQLCmdDef( column.createIndex( Name ) ) );
                }
                );

            if( CompositeIndex != null )
            {
                sql = $"CREATE UNIQUE INDEX IF NOT EXISTS {Name}_CompositeIndex ON {Name} ({string.Join( ", ", CompositeIndex )})";
                retVal.Add( new SQLCmdDef( sql ) );
            }

            return retVal;
        }

        public override string ToString()
        {
            List<string> tmp = [];
            createTable( null ).ForEach( cmd => { tmp.Add( cmd.ToString() ); } );
            return string.Join( ";\n", tmp );
        }

        public static string clearTable( string tableName )
        {
            string sql = $"DELETE FROM {tableName}";
            return sql;
        }

        private string clearTable()
        {
            return clearTable( Name );
        }

        private string insert( bool doNothingOnConflict )
        {
            List<string> colNames = [];
            string primaryIndexColumnName = String.Empty;
            foreach( TableColDef col in Columns )
            {
                if( col.DeprecatedColumn )
                    continue;
                if( col.IsPrimaryIndex )
                    primaryIndexColumnName = col.Name;
                colNames.Add( col.Name );
            }

            string sql =
                $"INSERT INTO \n" +
                $"    {Name}\n" +
                $"(\n     ";
            sql += String.Join( "\n    ,", colNames ) + "\n" +
                 $")\n" +
                 $"    VALUES\n" +
                 $"(\n"
                 ;

            bool first = true;
            foreach( string colName in colNames )
            {
                sql += "    ";
                if( first )
                    sql += " @";
                else
                    sql += ",@";
                sql += colName + "\n";
                first = false;
            }
            sql += $")\n";
            if( !primaryIndexColumnName.IsEmpty() )
            {
                sql +=
                    $"ON CONFLICT({primaryIndexColumnName})\n" +
                    "DO";
                if( doNothingOnConflict )
                    sql += " NOTHING\n";
                else
                {
                    sql += " UPDATE\n" +
                        "SET\n";
                    first = true;
                    foreach( string colName in colNames )
                    {
                        if( colName == primaryIndexColumnName )
                            continue;

                        sql += "    ";
                        if( first )
                            sql += " ";
                        else
                            sql += ",";
                        sql += $"{colName}=@{colName}\n";
                        first = false;
                    }
                }
            }
            return sql;
        }

        public static string dropTable( string tableName )
        {
            string sql = $"DROP TABLE IF EXISTS {tableName}";
            return sql;
        }

        private string dropTable()
        {
            return dropTable( Name );
        }

        public List<SQLCmdDef> GetSQLCommands( EAction action, Dictionary<string, HelperFuncs.ColumnInfo>? currentColumns = null, List<(string name, object? value)>? parameters = null )
        {
            var retVal = new List<SQLCmdDef>();
            switch( action )
            {
                case EAction.eClear:
                    retVal.Add( new SQLCmdDef( clearTable() ) );
                    break;
                case EAction.eDrop:
                    retVal.Add( new SQLCmdDef( dropTable() ) );
                    break;
                case EAction.eCreate:
                {
                    if( DeprecatedTable )
                        retVal.Add( new SQLCmdDef( dropTable() ) );
                    else
                        retVal.AddRange( createTable( currentColumns ) );
                    break;
                }
                case EAction.eRecreate:
                {
                    retVal.AddRange( GetSQLCommands( EAction.eDrop, currentColumns, parameters ) );
                    retVal.AddRange( GetSQLCommands( EAction.eCreate, currentColumns, parameters ) );
                    break;
                }
                case EAction.eInsertNoConflict:
                case EAction.eInsertUpdateOnConflict:
                {
                    if( !DeprecatedTable )
                        retVal.Add( new SQLCmdDef( insert( action == EAction.eInsertNoConflict ), parameters ) );
                }
                break;
            }

            return retVal;
        }

        public List<string> ColumnNames()
        {
            var retVal = new List<string>();
            foreach( TableColDef col in Columns )
            {
                if( col.DeprecatedColumn )
                    continue;
                retVal.Add( col.Name );
            }

            return retVal;
        }

        public async Task<bool> TableNeedsRebuildAsync( Statistics2026DB db, string? overrideTableName = null )
        {
            bool tableMissing = !( await HelperFuncs.TableExistsAsync( db, overrideTableName ?? Name ).ConfigureAwait( false ) );
            if( tableMissing )
                return false;

            Dictionary<string, HelperFuncs.ColumnInfo> allColumns = await HelperFuncs.ColumnInfosAsync( db, overrideTableName ?? Name ).ConfigureAwait( false );

            bool tableNeedsRebuilding = false;
            foreach( TableColDef currCol in Columns )
            {
                if( currCol.DeprecatedColumn )
                    continue;

                if ( allColumns.TryGetValue( currCol.Name, out HelperFuncs.ColumnInfo? colInfo ) )
                {
                    tableNeedsRebuilding = ( currCol.ColumnCausesRebuild( colInfo ) );
                }
                if( tableNeedsRebuilding )
                    break;
            }
            return tableNeedsRebuilding;
        }

        public async Task<List<(TableColDef colDef, HelperFuncs.ColumnInfo?)>> GetColumnStateAsync( Statistics2026DB db, string? overrideTableName = null )
        {
            List<(TableColDef colDef, HelperFuncs.ColumnInfo?)> retVal = [];
            foreach( TableColDef colDef in Columns )
            {
                if( colDef.DeprecatedColumn )
                    continue;
                (TableColDef colDef, HelperFuncs.ColumnInfo? colInfo) curr = (colDef, null);
                curr.colInfo = await HelperFuncs.ColumnInfoAsync( db, overrideTableName ?? Name, colDef.Name ).ConfigureAwait( false );

                retVal.Add( curr );
            }
            return retVal;

        }

        public async Task<List<SQLCmdDef>> RebuildTableAsync( Statistics2026DB db, string? overrideTableName = null )
        {
            List<SQLCmdDef> cmds = [];
            cmds.Add( new SQLCmdDef( $"ALTER TABLE {overrideTableName ?? Name} RENAME TO {overrideTableName ?? Name}_old" ) );

            List<SQLCmdDef> sqlCmds = GetSQLCommands( TableDef.EAction.eCreate );
            int indexPos = -1;
            for( int ii = 0; ii < sqlCmds.Count; ++ii )
            {
                SQLCmdDef cmd = sqlCmds[ ii ];
                if( ( indexPos == -1 ) && cmd.Statement.StartsWith( "CREATE INDEX" ) )
                {
                    indexPos = ii;
                }
                cmds.Add( cmd );
            }

            List<string> targetColumns = [];
            List<string> sourceColumns = [];
            List<(TableColDef colDef, HelperFuncs.ColumnInfo? colInfo)> columnState = await GetColumnStateAsync( db, overrideTableName ).ConfigureAwait( false );

            foreach( (TableColDef colDef, HelperFuncs.ColumnInfo? colInfo) column in columnState )
            {
                if( column.colDef.DeprecatedColumn )
                    continue;

                targetColumns.Add( column.colDef.Name );
                if( column.colInfo != null )
                {
                    sourceColumns.Add( column.colDef.Name );
                }
                else
                {
                    sourceColumns.Add( $"''" );
                }
            }

            string allTargetColumns = targetColumns.Join( ", " );
            string allSourceColumns = sourceColumns.Join( ", " );

            cmds.Insert( indexPos, new SQLCmdDef( $"INSERT INTO {overrideTableName ?? Name} ({allTargetColumns}) SELECT {allSourceColumns} from {overrideTableName ?? Name}_old" ) );
            cmds.Insert( indexPos + 1, new SQLCmdDef( $"DROP TABLE {overrideTableName ?? Name}_old" ) );

            return cmds;
        }

        public TableDef( TableDef other )
        {
            Name = other.Name;
            Indexes = new List<string>( other.Indexes );
            Columns = [];
            foreach( TableColDef col in other.Columns )
            {
                Columns.Add( new TableColDef( col ) );
            }
            CompositeIndex = other.CompositeIndex ?? new List<string>( other.CompositeIndex );
            DeprecatedTable = other.DeprecatedTable;
            ValidationRequiresData = other.ValidationRequiresData;
        }

        public string Name { get; private set; }
        public List<TableColDef> Columns { get; private set; }
        public List<string> Indexes { get; private set; }
        public List<string>? CompositeIndex { get; set; } = null;
        public bool DeprecatedTable { get; set; } = false;
        public bool ValidationRequiresData { get; set; } = true;
    }
}
