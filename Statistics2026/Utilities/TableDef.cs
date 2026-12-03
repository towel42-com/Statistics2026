using MediaBrowser.Controller.Configuration;
using ServiceStack;
using Statistics2026.Data;

namespace Statistics2026.Utilities
{
    public class TableColDef
    {
        public TableColDef( string columnName, string columnType, bool allowNull, bool isPrimaryIndex = false, string defaultValue = "" )
        {
            if( columnName == null || columnName == string.Empty )
                throw new ArgumentException( "TableColDef: Must define the column name" );
            if( columnType == null || columnType == string.Empty )
                throw new ArgumentException( "TableColDef: Must define the column type" );

            Name = columnName;
            Type = columnType;
            AllowNull = allowNull;
            IsPrimaryIndex = isPrimaryIndex;
            DefaultValue = defaultValue;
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

        public List<SQLCmdDef> AlterCmds( string tableName )
        {
            var retVal = new List<SQLCmdDef>();
            if( DeprecatedColumn )
            {
                string idxName = getIndexName( tableName );
                retVal.Add( new SQLCmdDef( $"DROP INDEX IF EXISTS {idxName}", true ) );
                retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableName} DROP COLUMN {Name}", true ) );
            }
            else if( FormerColumnName != null )
            {
                retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableName} RENAME COLUMN {FormerColumnName} TO {Name}", true ) );
            }
            else
            {
                retVal.Add( new SQLCmdDef( $"ALTER TABLE {tableName} ADD COLUMN {ToString( true )}", true ) );
            }

            return retVal;
        }

        public string ToString( bool alter )
        {
            string retVal = $"{Name} {Type}";
            if( DefaultValue != null && DefaultValue != string.Empty )
                retVal += $" DEFAULT '{DefaultValue}'";
            if( !alter && !AllowNull )
                retVal += " NOT NULL";
            if( IsPrimaryIndex )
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
            AllowNull = other.AllowNull;
            IsPrimaryIndex = other.IsPrimaryIndex;
            DeprecatedColumn = other.DeprecatedColumn;
            FormerColumnName = other.FormerColumnName ?? null;
            DefaultValue = other.DefaultValue ?? null;

        }

        public string Name { get; private set; } = string.Empty;
        public string Type { get; private set; } = string.Empty;
        public bool AllowNull { get; private set; } = false;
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

        private List<SQLCmdDef> createTable()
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
                retVal.AddRange( column.AlterCmds( Name ) );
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
            createTable().ForEach( cmd => { tmp.Add( cmd.ToString() ); } );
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

        public List<SQLCmdDef> GetSQLCommands( EAction action, List<(string name, object? value)>? parameters = null )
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
                        retVal.AddRange( createTable() );
                    break;
                }
                case EAction.eRecreate:
                {
                    retVal.AddRange( GetSQLCommands( EAction.eDrop ) );
                    retVal.AddRange( GetSQLCommands( EAction.eCreate ) );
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

        public async Task<bool> TableNeedsRebuildAsync( Statistics2026DB db )
        {
            bool tableMissing = !( await HelperFuncs.TableExistsAsync( db, Name ).ConfigureAwait( false ) );
            if( tableMissing )
                return false;

            bool tableNeedsRebuilding = false;
            foreach( TableColDef currCol in Columns )
            {
                if( currCol.DeprecatedColumn )
                    continue;

                (bool exists, bool isPK) = await HelperFuncs.ColumnExistsAsync( db, Name, currCol.Name ).ConfigureAwait( false );
                tableNeedsRebuilding = tableNeedsRebuilding || ( isPK != currCol.IsPrimaryIndex );
                if( tableNeedsRebuilding )
                    break;
            }
            return tableNeedsRebuilding;
        }

        public async Task<List<(TableColDef colDef, bool exists, bool isPrimaryKey)>> GetColumnStateAsync( Statistics2026DB db )
        {
            List<(TableColDef colDef, bool exists, bool isPrimaryKey)> retVal = [];
            foreach( TableColDef colDef in Columns )
            {
                if( colDef.DeprecatedColumn )
                    continue;
                (TableColDef colDef, bool exists, bool isPrimaryKey) curr = (colDef, false, false);
                (curr.exists, curr.isPrimaryKey) = await HelperFuncs.ColumnExistsAsync( db, Name, colDef.Name ).ConfigureAwait( false );
                retVal.Add( curr );
            }
            return retVal;

        }

        public async Task<List<SQLCmdDef>> RebuildTableAsync( Statistics2026DB db )
        {
            List<SQLCmdDef> cmds = [];
            cmds.Add( new SQLCmdDef( $"ALTER TABLE {Name} RENAME TO {Name}_old" ) );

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
            List<(TableColDef colDef, bool exists, bool isPrimaryKey)> columnState = await GetColumnStateAsync( db ).ConfigureAwait( false );

            foreach( (TableColDef colDef, bool exists, bool isPrimaryKey) column in columnState )
            {
                if( column.colDef.DeprecatedColumn )
                    continue;

                targetColumns.Add( column.colDef.Name );
                if( column.exists )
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

            cmds.Insert( indexPos, new SQLCmdDef( $"INSERT INTO {Name} ({allTargetColumns}) SELECT {allSourceColumns} from {Name}_old" ) );
            cmds.Insert( indexPos + 1, new SQLCmdDef( $"DROP TABLE {Name}_old" ) );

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
