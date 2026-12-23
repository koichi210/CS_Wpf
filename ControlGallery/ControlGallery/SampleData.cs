using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace ControlGallery
{
    /// <summary>表や一覧の見本に出す1行</summary>
    public class SampleItem
    {
        public String Name { get; set; }
        public Int32 Price { get; set; }
        public Boolean InStock { get; set; }
    }

    /// <summary>木の形の見本に出す1項目</summary>
    public class SampleNode
    {
        public String Name { get; set; }
        public List<SampleNode> Children { get; set; } = new List<SampleNode>();
    }

    /// <summary>見本に出すダミーのデータ。XAML から Binding で読む</summary>
    public class SampleData
    {
        public ObservableCollection<SampleItem> Items { get; } = new ObservableCollection<SampleItem>
        {
            new SampleItem { Name = "ノート", Price = 180, InStock = true },
            new SampleItem { Name = "えんぴつ", Price = 90, InStock = true },
            new SampleItem { Name = "消しゴム", Price = 120, InStock = false },
        };

        public List<SampleNode> Nodes { get; } = new List<SampleNode>
        {
            new SampleNode
            {
                Name = "文房具",
                Children =
                {
                    new SampleNode { Name = "書くもの", Children = { new SampleNode { Name = "えんぴつ" }, new SampleNode { Name = "ペン" } } },
                    new SampleNode { Name = "紙", Children = { new SampleNode { Name = "ノート" } } },
                },
            },
        };
    }
}
