
using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Msagl.Drawing;
using Microsoft.Msagl.GraphViewerGdi;
using Color = Microsoft.Msagl.Drawing.Color;

namespace DatabaseVisualizer
{
    public partial class Form1 : Form
    {
        private const string ConnectionString = "Data Source=RIKI-FISHER\\SQLEXPRESS01;Initial Catalog=AdventureWorks;Integrated Security=True;Connect Timeout=30;Encrypt=False";
        private Graph graph;
        private Dictionary<string, List<ColumnInfo>> tableColumns = new Dictionary<string, List<ColumnInfo>>();
        private Dictionary<string, List<ForeignKeyInfo>> foreignKeys = new Dictionary<string, List<ForeignKeyInfo>>();
        private ToolTip tooltip;

        public Form1()
        {
            InitializeComponent();
            tooltip = new ToolTip();
            tooltip.AutoPopDelay = 5000;
            tooltip.InitialDelay = 500;
            tooltip.ReshowDelay = 500;
            this.Load += Form1_Load;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            try
            {
                LoadDatabaseSchema();
                CreateGraph();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadDatabaseSchema()
        {
            using (SqlConnection connection = new SqlConnection(ConnectionString))
            {
                connection.Open();
                LoadTableColumns(connection);
                LoadForeignKeys(connection);
            }
        }

        private void LoadTableColumns(SqlConnection connection)
        {
            string columnsQuery = @"
                SELECT 
                    t.TABLE_SCHEMA,
                    t.TABLE_NAME,
                    c.COLUMN_NAME,
                    c.DATA_TYPE,
                    c.IS_NULLABLE,
                    CASE 
                        WHEN pk.COLUMN_NAME IS NOT NULL THEN 'PRIMARY KEY'
                        WHEN fk.COLUMN_NAME IS NOT NULL THEN 'FOREIGN KEY'
                        ELSE ''
                    END as KEY_TYPE
                FROM INFORMATION_SCHEMA.TABLES t
                INNER JOIN INFORMATION_SCHEMA.COLUMNS c ON t.TABLE_NAME = c.TABLE_NAME AND t.TABLE_SCHEMA = c.TABLE_SCHEMA
                LEFT JOIN (
                    SELECT ku.TABLE_SCHEMA, ku.TABLE_NAME, ku.COLUMN_NAME
                    FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS AS tc
                    INNER JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE AS ku
                        ON tc.CONSTRAINT_TYPE = 'PRIMARY KEY' 
                        AND tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME
                        AND tc.TABLE_SCHEMA = ku.TABLE_SCHEMA
                        AND tc.TABLE_NAME = ku.TABLE_NAME
                ) pk ON c.TABLE_SCHEMA = pk.TABLE_SCHEMA AND c.TABLE_NAME = pk.TABLE_NAME AND c.COLUMN_NAME = pk.COLUMN_NAME
                LEFT JOIN (
                    SELECT ku.TABLE_SCHEMA, ku.TABLE_NAME, ku.COLUMN_NAME
                    FROM INFORMATION_SCHEMA.TABLE_CONSTRAINTS AS tc
                    INNER JOIN INFORMATION_SCHEMA.KEY_COLUMN_USAGE AS ku
                        ON tc.CONSTRAINT_TYPE = 'FOREIGN KEY' 
                        AND tc.CONSTRAINT_NAME = ku.CONSTRAINT_NAME
                        AND tc.TABLE_SCHEMA = ku.TABLE_SCHEMA
                        AND tc.TABLE_NAME = ku.TABLE_NAME
                ) fk ON c.TABLE_SCHEMA = fk.TABLE_SCHEMA AND c.TABLE_NAME = fk.TABLE_NAME AND c.COLUMN_NAME = fk.COLUMN_NAME
                WHERE t.TABLE_TYPE = 'BASE TABLE'
                ORDER BY t.TABLE_SCHEMA, t.TABLE_NAME, c.ORDINAL_POSITION";

            using (SqlCommand command = new SqlCommand(columnsQuery, connection))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string tableKey = $"{reader["TABLE_SCHEMA"]}.{reader["TABLE_NAME"]}";

                    if (!tableColumns.ContainsKey(tableKey))
                        tableColumns[tableKey] = new List<ColumnInfo>();

                    tableColumns[tableKey].Add(new ColumnInfo
                    {
                        ColumnName = reader["COLUMN_NAME"].ToString(),
                        DataType = reader["DATA_TYPE"].ToString(),
                        IsNullable = reader["IS_NULLABLE"].ToString() == "YES",
                        KeyType = reader["KEY_TYPE"].ToString()
                    });
                }
            }
        }

        private void LoadForeignKeys(SqlConnection connection)
        {
            string foreignKeysQuery = @"
                SELECT 
                    fk.name AS FK_NAME,
                    tp.name AS PARENT_TABLE,
                    cp.name AS PARENT_COLUMN,
                    tr.name AS REFERENCED_TABLE,
                    cr.name AS REFERENCED_COLUMN,
                    OBJECT_SCHEMA_NAME(fk.parent_object_id) AS PARENT_SCHEMA,
                    OBJECT_SCHEMA_NAME(fk.referenced_object_id) AS REFERENCED_SCHEMA,
                    fk.delete_referential_action_desc,
                    fk.update_referential_action_desc,
                    -- Get cardinality information
                    CASE 
                        WHEN EXISTS (
                            SELECT 1 FROM sys.indexes si 
                            WHERE si.object_id = fk.parent_object_id 
                            AND si.is_unique = 1
                            AND EXISTS (
                                SELECT 1 FROM sys.index_columns sic 
                                WHERE sic.object_id = si.object_id 
                                AND sic.index_id = si.index_id 
                                AND sic.column_id = cp.column_id
                            )
                        ) THEN 'One'
                        ELSE 'Many'
                    END as PARENT_CARDINALITY,
                    CASE 
                        WHEN EXISTS (
                            SELECT 1 FROM sys.indexes si 
                            WHERE si.object_id = fk.referenced_object_id 
                            AND si.is_unique = 1
                            AND EXISTS (
                                SELECT 1 FROM sys.index_columns sic 
                                WHERE sic.object_id = si.object_id 
                                AND sic.index_id = si.index_id 
                                AND sic.column_id = cr.column_id
                            )
                        ) THEN 'One'
                        ELSE 'Many'
                    END as REFERENCED_CARDINALITY
                FROM sys.foreign_keys fk
                INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
                INNER JOIN sys.tables tp ON fk.parent_object_id = tp.object_id
                INNER JOIN sys.tables tr ON fk.referenced_object_id = tr.object_id
                INNER JOIN sys.columns cp ON fk.parent_object_id = cp.object_id AND fkc.parent_column_id = cp.column_id
                INNER JOIN sys.columns cr ON fk.referenced_object_id = cr.object_id AND fkc.referenced_column_id = cr.column_id
                ORDER BY tp.name, fk.name";

            using (SqlCommand command = new SqlCommand(foreignKeysQuery, connection))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                while (reader.Read())
                {
                    string parentTable = $"{reader["PARENT_SCHEMA"]}.{reader["PARENT_TABLE"]}";

                    if (!foreignKeys.ContainsKey(parentTable))
                        foreignKeys[parentTable] = new List<ForeignKeyInfo>();

                    foreignKeys[parentTable].Add(new ForeignKeyInfo
                    {
                        ForeignKeyName = reader["FK_NAME"].ToString(),
                        ParentTable = parentTable,
                        ParentColumn = reader["PARENT_COLUMN"].ToString(),
                        ReferencedTable = $"{reader["REFERENCED_SCHEMA"]}.{reader["REFERENCED_TABLE"]}",
                        ReferencedColumn = reader["REFERENCED_COLUMN"].ToString(),
                        DeleteAction = reader["delete_referential_action_desc"].ToString(),
                        UpdateAction = reader["update_referential_action_desc"].ToString(),
                        ParentCardinality = reader["PARENT_CARDINALITY"].ToString(),
                        ReferencedCardinality = reader["REFERENCED_CARDINALITY"].ToString()
                    });
                }
            }
        }

        private void CreateGraph()
        {
            graph = new Graph("AdventureWorks Database Schema");

            foreach (var tableEntry in tableColumns)
            {
                CreateTableNode(tableEntry.Key, tableEntry.Value);
            }

            foreach (var fkEntry in foreignKeys)
            {
                foreach (var fk in fkEntry.Value)
                {
                    CreateForeignKeyEdge(fk);
                }
            }

            graph.LayoutAlgorithmSettings = new Microsoft.Msagl.Layout.Layered.SugiyamaLayoutSettings();
            graph.Attr.LayerDirection = LayerDirection.TB;
            graph.Attr.BackgroundColor = Color.White;

            viewer.Graph = graph;

            viewer.MouseMove += Viewer_MouseMove;
        }

        private void CreateTableNode(string tableName, List<ColumnInfo> columns)
        {
            Node node = graph.AddNode(tableName);

            string label = CreateStyledTableLabel(tableName, columns);
            node.LabelText = label;

            node.Attr.Shape = Shape.Box;
            node.Attr.FillColor = Color.LightSteelBlue;  
            node.Attr.Color = Color.DarkBlue;           
            node.Attr.LabelMargin = 8;
            node.Attr.Padding = 5;

            node.Label.FontSize = 9;
            node.Label.FontColor = Color.Black;
            node.Label.FontName = "Arial";
        }

        private string CreateStyledTableLabel(string tableName, List<ColumnInfo> columns)
        {
            string tableDisplayName = tableName.Split('.').Last();

            string label = $"{tableDisplayName}\\n";
            label += new string('=', Math.Max(tableDisplayName.Length, 15)) + "\\n";

            var primaryKeys = columns.Where(c => c.KeyType == "PRIMARY KEY").ToList();
            var foreignKeys = columns.Where(c => c.KeyType == "FOREIGN KEY").ToList();
            var regularColumns = columns.Where(c => string.IsNullOrEmpty(c.KeyType)).ToList();

            foreach (var column in primaryKeys)
            {
                label += $"{column.ColumnName} (PK)\\n";
            }

            foreach (var column in foreignKeys)
            {
                label += $"{column.ColumnName} (FK)\\n";
            }

            if (primaryKeys.Any() || foreignKeys.Any())
            {
                label += new string('-', Math.Max(tableDisplayName.Length, 15)) + "\\n";
            }

            foreach (var column in regularColumns)
            {
                label += $"{column.ColumnName}\\n";
            }

            return label;
        }

        private void CreateForeignKeyEdge(ForeignKeyInfo fk)
        {
            if (graph.FindNode(fk.ParentTable) != null && graph.FindNode(fk.ReferencedTable) != null)
            {
                Edge edge = graph.AddEdge(fk.ParentTable, fk.ReferencedTable);

                edge.Attr.ArrowheadAtTarget = ArrowStyle.Normal;
                edge.Attr.Color = Color.Red;
                edge.Attr.LineWidth = 2;

                string cardinality = GetCardinalityDescription(fk.ParentCardinality, fk.ReferencedCardinality);
                string tooltipText = $"Relationship: {fk.ForeignKeyName}\\n";
                tooltipText += $"From: {fk.ParentTable}.{fk.ParentColumn}\\n";
                tooltipText += $"To: {fk.ReferencedTable}.{fk.ReferencedColumn}\\n";
                tooltipText += $"Cardinality: {cardinality}\\n";
                tooltipText += $"Delete Rule: {fk.DeleteAction}\\n";
                tooltipText += $"Update Rule: {fk.UpdateAction}";

                edge.Attr.Id = tooltipText;

                edge.LabelText = GetCardinalitySymbol(fk.ParentCardinality, fk.ReferencedCardinality);
                if (edge.Label != null)
                {
                    edge.Label.FontSize = 8;
                    edge.Label.FontColor = Color.DarkRed;
                }
            }
        }

        private string GetCardinalityDescription(string parentCard, string referencedCard)
        {
            if (parentCard == "One" && referencedCard == "One")
                return "One-to-One (1:1)";
            else if (parentCard == "Many" && referencedCard == "One")
                return "Many-to-One (N:1)";
            else if (parentCard == "One" && referencedCard == "Many")
                return "One-to-Many (1:N)";
            else
                return "Many-to-Many (N:N)";
        }

        private string GetCardinalitySymbol(string parentCard, string referencedCard)
        {
            if (parentCard == "One" && referencedCard == "One")
                return "1:1";
            else if (parentCard == "Many" && referencedCard == "One")
                return "N:1";
            else if (parentCard == "One" && referencedCard == "Many")
                return "1:N";
            else
                return "N:N";
        }

        private void Viewer_MouseMove(object sender, MouseEventArgs e)
        {
            try
            {
                var objectUnderCursor = viewer.GetObjectAt(e.X, e.Y);

                if (objectUnderCursor is Microsoft.Msagl.GraphViewerGdi.DEdge dEdge &&
                    !string.IsNullOrEmpty(dEdge.Edge.Attr.Id))
                {
                    string tooltipText = dEdge.Edge.Attr.Id.Replace("\\n", "\n");
                    tooltip.SetToolTip(viewer, tooltipText);
                }
                else
                {
                    tooltip.SetToolTip(viewer, "");
                }
            }
            catch
            {
            }
        }
    }

    public class ColumnInfo
    {
        public string ColumnName { get; set; }
        public string DataType { get; set; }
        public bool IsNullable { get; set; }
        public string KeyType { get; set; }
    }

    public class ForeignKeyInfo
    {
        public string ForeignKeyName { get; set; }
        public string ParentTable { get; set; }
        public string ParentColumn { get; set; }
        public string ReferencedTable { get; set; }
        public string ReferencedColumn { get; set; }
        public string DeleteAction { get; set; }
        public string UpdateAction { get; set; }
        public string ParentCardinality { get; set; }
        public string ReferencedCardinality { get; set; }
    }
}