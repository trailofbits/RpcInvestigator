using RpcInvestigator.Windows.Controls;
using System.Collections.Generic;
using System.Linq;
using RpcInvestigator.Util;
using System;
using System.Security.AccessControl;
using System.Windows.Forms;
using NtApiDotNet;

namespace RpcInvestigator.Windows
{
    public partial class SecurityDescriptorView : Form
    {
        private RichTextBox richTextBox1;
        private CheckedListBox checkedListBox1;
        private DetailsList<AceView> entries;
        private Button button1;

        public SecurityDescriptorView()
        {
            InitializeComponent();
        }

        private static AceView CreateRow(Ace ace)
        {
            AceView aceView = new AceView();
            aceView.Flags = ace.Flags;
            aceView.Type = ace.Type;
            aceView.Mask = ace.Mask;
            aceView.Sid = ace.Sid.ToString() + " (" + ace.Sid.Name + ")";

            return aceView;
        }

        public void AddOwner(
            string Owner    
        )
        {
            this.richTextBox1.Text += "Owner: " + Owner + "\n";
        }
        public void AddGroup(
            string Group
        )
        {
            this.richTextBox1.Text += "Group: " + Group + "\n";
        }

        private void InitializeComponent()
        {
            this.button1 = new System.Windows.Forms.Button();
            this.richTextBox1 = new System.Windows.Forms.RichTextBox();
            this.checkedListBox1 = new System.Windows.Forms.CheckedListBox();
            this.entries = new DetailsList<AceView>("entries");
            this.SuspendLayout();
            // 
            // button1
            // 
            this.button1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.button1.Location = new System.Drawing.Point(543, 262);
            this.button1.Name = "button1";
            this.button1.Size = new System.Drawing.Size(71, 26);
            this.button1.TabIndex = 0;
            this.button1.Text = "OK";
            this.button1.UseVisualStyleBackColor = true;
            this.button1.Click += new System.EventHandler(this.button1_Click);
            // 
            // richTextBox1
            // 
            this.richTextBox1.Anchor = ((System.Windows.Forms.AnchorStyles)(((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Left) 
            | System.Windows.Forms.AnchorStyles.Right)));
            this.richTextBox1.Location = new System.Drawing.Point(12, 158);
            this.richTextBox1.Name = "richTextBox1";
            this.richTextBox1.ReadOnly = true;
            this.richTextBox1.Size = new System.Drawing.Size(304, 100);
            this.richTextBox1.TabIndex = 2;
            this.richTextBox1.Text = "";
            // 
            // checkedListBox1
            // 
            this.checkedListBox1.Anchor = ((System.Windows.Forms.AnchorStyles)((System.Windows.Forms.AnchorStyles.Bottom | System.Windows.Forms.AnchorStyles.Right)));
            this.checkedListBox1.FormattingEnabled = true;
            this.checkedListBox1.Items.AddRange(new object[] {
            "Connect",
            "Delete",
            "Read Control",
            "Write DAC",
            "Write Owner",
            "Synchronize"});
            this.checkedListBox1.Location = new System.Drawing.Point(322, 158);
            this.checkedListBox1.Name = "checkedListBox1";
            this.checkedListBox1.SelectionMode = System.Windows.Forms.SelectionMode.None;
            this.checkedListBox1.Size = new System.Drawing.Size(292, 89);
            this.checkedListBox1.TabIndex = 3;
            // 
            // entries
            //
            this.entries.Dock = DockStyle.None;
            this.entries.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.entries.Location = new System.Drawing.Point(12, 12);
            this.entries.Size = new System.Drawing.Size(602, 140);
            this.entries.TabIndex = 4;
            this.entries.MultiSelect = false;
            this.entries.SelectionChanged += EntrySelectionChanged;
            //
            // SecurityDescriptorView
            // 
            this.ClientSize = new System.Drawing.Size(626, 300);
            this.Controls.Add(this.entries);
            this.Controls.Add(this.checkedListBox1);
            this.Controls.Add(this.richTextBox1);
            this.Controls.Add(this.button1);
            this.Name = "SecurityDescriptorView";
            this.Text = "Security Descriptor";
            this.ResumeLayout(false);

        }

        private void EntrySelectionChanged(object sender, EventArgs e)
        {
            uint mask = entries.SelectedModels.FirstOrDefault()?.Mask.Access ?? 0;
            uint[] rights = { 1, 0x10000, 0x20000, 0x40000, 0x80000, 0x100000 };
            for (int i = 0; i < rights.Length; i++)
            {
                checkedListBox1.SetItemChecked(i, (mask & rights[i]) != 0);
            }
        }

        public void BuildSdView(
            string SddlString
        )
        {
            RawSecurityDescriptor descriptor;
            try
            {
                descriptor = new RawSecurityDescriptor(SddlString);
            }
            catch (Exception ex)
            {
                throw new Exception("Unable to create RawSecurityDescriptor from " +
                    "the provided SDDL string '" + SddlString + "':  " + ex.Message);
            }

            AddOwner(SddlParser.SidToString(descriptor.Owner));
            AddGroup(SddlParser.SidToString(descriptor.Group));
            if (descriptor.DiscretionaryAcl == null)
            {
                return;
            }
            var rows = new List<AceView>();
            foreach (var ace in descriptor.DiscretionaryAcl)
            {
                var ntAce = SddlParser.GetAce(ace);
                if (ntAce != null)
                {
                    rows.Add(CreateRow(ntAce));
                }
            }
            entries.SetRows(rows);
        }

        private void button1_Click(object sender, EventArgs e)
        {
            this.Close();
        }
    }
    class AceView
    {
        public string Sid { get; set; }
        public AccessMask Mask { get; set; }
        public NtApiDotNet.AceType Type { get; set; }
        public NtApiDotNet.AceFlags Flags { get; set; }
    }
}
