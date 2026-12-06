using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Phainon
{
    internal sealed partial class MainWindow
    {
        private const int CalendarPageId231 = 7, SavingsPageId231 = 8;
        internal void OpenToolboxPreview231()=>SelectPage(4);
        private FrameworkElement ToolboxLanding231()
        {
            var body=Ui.Stack(10);
            body.Children.Add(Ui.Text("选择一个工具开始使用。",13,false,true));
            void Tool(string name,string description,string glyph,int target)
            {
                var content=Ui.Horizontal(16);content.Children.Add(Ui.Icon(glyph,27));
                var labels=Ui.Stack(5);labels.Children.Add(Ui.Text(name,20,true));labels.Children.Add(Ui.Text(description,13,false,true));content.Children.Add(labels);
                var button=Ui.Button(name,()=>{if(target==CalendarPageId231)calendarExpanded231=false;Navigate(target);});button.Content=content;button.Padding=new Thickness(16,14,16,14);button.CornerRadius=new CornerRadius(12);button.HorizontalAlignment=HorizontalAlignment.Stretch;button.HorizontalContentAlignment=HorizontalAlignment.Left;button.Background=Ui.PanelBrush();body.Children.Add(button);
            }
            Tool("日期计算器","版本、上下半卡池、周年日期与分钟倒计时。","\uE787",CalendarPageId231);
            Tool("攒抽计算器","输入现有资源，预测目标卡池开始与结束时能攒多少抽。","\uE8EF",SavingsPageId231);
            Tool("兑换码","实时查看四款游戏的兑换码，按版本筛选、标记和复制。","\uE8D4",CodesPageId241);
            return PageLayout("工具箱","\uEC7A",Ui.Scroll(body));
        }
        private Button ToolboxBack231()
        {
            var back=Ui.Button("返回工具箱",()=>Navigate(4));back.Content=Ui.Icon("\uE72B",16);back.Width=back.MinWidth=36;back.Padding=new Thickness(0);ToolTipService.SetToolTip(back,L10n.T("返回工具箱"));return back;
        }
    }
}
