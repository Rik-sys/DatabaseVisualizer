namespace DatabaseVisualizer
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;
        private Microsoft.Msagl.GraphViewerGdi.GViewer viewer;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.viewer = new Microsoft.Msagl.GraphViewerGdi.GViewer();
            this.SuspendLayout();

            this.viewer.Dock = System.Windows.Forms.DockStyle.Fill;
            this.viewer.Location = new System.Drawing.Point(0, 0);
            this.viewer.Name = "viewer";
            this.viewer.Size = new System.Drawing.Size(1200, 800);
            this.viewer.TabIndex = 0;
            this.viewer.Graph = null;

            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 16F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1200, 800);
            this.Controls.Add(this.viewer);
            this.Name = "Form1";
            this.Text = "Adventure Works Database Schema Visualizer";
            this.WindowState = System.Windows.Forms.FormWindowState.Maximized;
            this.ResumeLayout(false);
        }
    }
}