using System;
using System.Windows;
using System.Windows.Controls;

namespace ControlGallery
{
    /// <summary>見本1つ分の枠。Header に部品の名前、Usage に使いどころ、中身に実物を置く</summary>
    public class ControlSample : HeaderedContentControl
    {
        public static readonly DependencyProperty UsageProperty = DependencyProperty.Register(
            nameof(Usage), typeof(String), typeof(ControlSample), new PropertyMetadata(String.Empty));

        public String Usage
        {
            get { return (String)GetValue(UsageProperty); }
            set { SetValue(UsageProperty, value); }
        }

        /// <summary>名前か使いどころに、探している言葉が入っているか(大文字小文字は区別しない)</summary>
        public Boolean Matches(String keyword)
        {
            return Contains(Header as String, keyword) || Contains(Usage, keyword);
        }

        private static Boolean Contains(String text, String keyword)
        {
            return text != null && text.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
