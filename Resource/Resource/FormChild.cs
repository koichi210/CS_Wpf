using System;
using System.Windows.Forms;

namespace Resource
{
    public partial class FormChild : Form
    {
        public FormChild()
        {
            InitializeComponent();
            this.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        }

        private void button1_Click(object sender, EventArgs e)
        {
            MessageBox.Show("Formダイアログのボタンがクリックされました");
        }
    }
}
