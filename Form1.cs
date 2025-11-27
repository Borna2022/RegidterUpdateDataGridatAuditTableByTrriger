using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WindowsFormsApp1
{
    public partial class Form1 : Form
    {
        SqlConnection conn;
        DataTable pivotTable;

        public Form1()
        {
            InitializeComponent();
            this.Load += Form1_Load;
            dataGridView1.CellEndEdit += dataGridView1_CellEndEdit;
            //dataGridView1.CurrentCellDirtyStateChanged += DataGridView1_CurrentCellDirtyStateChanged;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            // Initialize connection
            conn = new SqlConnection("Server=.;Database=Test;Trusted_Connection=True;");

            // Load pivoted data into DataTable
            string query = @"
                SELECT Fsg_Row,
                       MAX(CASE WHEN Fsg_GroupId = 1 THEN Fsg_MixedZoneSteelGroup END) AS Group1,
                       MAX(CASE WHEN Fsg_GroupId = 2 THEN Fsg_MixedZoneSteelGroup END) AS Group2
                FROM dbo.TMixedZoneSteelGroup
                GROUP BY Fsg_Row
                ORDER BY Fsg_Row";

            SqlDataAdapter adapter = new SqlDataAdapter(query, conn);
            pivotTable = new DataTable();
            adapter.Fill(pivotTable);

            // Bind to DataGridView
            dataGridView1.DataSource = pivotTable;
            dataGridView1.AllowUserToAddRows = false;
        }

        // Commit cell edit immediately when user leaves cell
        //private void DataGridView1_CurrentCellDirtyStateChanged(object sender, EventArgs e)
        //{
        //    if (dataGridView1.IsCurrentCellDirty)
        //        dataGridView1.CommitEdit(DataGridViewDataErrorContexts.Commit);
        //}

        // Handle cell value change and update database

        private void dataGridView1_CellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;

            try
            {
                var row = dataGridView1.Rows[e.RowIndex];
                if (row.Cells["Fsg_Row"].Value == null) return;

                int fsgRow = Convert.ToInt32(row.Cells["Fsg_Row"].Value);
                string columnName = dataGridView1.Columns[e.ColumnIndex].Name;

                int groupId = columnName == "Group1" ? 1 :
                              columnName == "Group2" ? 2 : 0;
                if (groupId == 0) return;

                // New value
                object newValueObj = row.Cells[e.ColumnIndex].Value;
                int newValue = 0;
                bool hasNewValue = false;
                if (newValueObj != null && newValueObj != DBNull.Value && !string.IsNullOrWhiteSpace(newValueObj.ToString()))
                {
                    if (int.TryParse(newValueObj.ToString(), out newValue))
                        hasNewValue = true;
                    else
                    {
                        MessageBox.Show("Invalid value. Please enter a number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                }

                // اگر هیچ مقدار جدیدی وارد نشده، ادامه نده
                if (!hasNewValue) return;

                using (var localConn = new SqlConnection("Server=.;Database=Test;Trusted_Connection=True;"))
                {
                    localConn.Open();

                    const string checkSql = "SELECT COUNT(*) FROM dbo.TMixedZoneSteelGroup WHERE Fsg_GroupId=@gid AND Fsg_Row=@row;";
                    using (var checkCmd = new SqlCommand(checkSql, localConn))
                    {
                        checkCmd.Parameters.AddWithValue("@gid", groupId);
                        checkCmd.Parameters.AddWithValue("@row", fsgRow);
                        int count = (int)checkCmd.ExecuteScalar();

                        if (count > 0)
                        {
                            const string updateSql = @"
                        UPDATE dbo.TMixedZoneSteelGroup
                        SET Fsg_MixedZoneSteelGroup = @val
                        WHERE Fsg_GroupId=@gid AND Fsg_Row=@row;";
                            using (var updateCmd = new SqlCommand(updateSql, localConn))
                            {
                                updateCmd.Parameters.AddWithValue("@gid", groupId);
                                updateCmd.Parameters.AddWithValue("@row", fsgRow);
                                updateCmd.Parameters.AddWithValue("@val", newValue);
                                updateCmd.ExecuteNonQuery();
                            }
                        }
                        else
                        {
                            const string insertSql = @"
                        INSERT INTO dbo.TMixedZoneSteelGroup (Fsg_GroupId, Fsg_Row, Fsg_MixedZoneSteelGroup)
                        VALUES (@gid, @row, @val);";
                            using (var insertCmd = new SqlCommand(insertSql, localConn))
                            {
                                insertCmd.Parameters.AddWithValue("@gid", groupId);
                                insertCmd.Parameters.AddWithValue("@row", fsgRow);
                                insertCmd.Parameters.AddWithValue("@val", newValue);
                                insertCmd.ExecuteNonQuery();
                            }
                        }
                    }
                }

                // Sync local pivotTable
                pivotTable.Rows[e.RowIndex][columnName] = newValue;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error updating database:\n" + ex.Message,
                                "Update Error",
                                MessageBoxButtons.OK,
                                MessageBoxIcon.Error);
            }
        }

    }
}
