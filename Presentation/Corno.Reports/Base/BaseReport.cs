using System;
using System.Collections;
using System.Data;
using System.Linq;
using Corno.Logger;
using Telerik.Reporting;
using Telerik.Reporting.Drawing;
using Telerik.ReportViewer.Common;

namespace Corno.Reports.Base
{
    public class BaseReport : Report
    {
        public const string DataNotAvailableMessage = "Data not available.";

        #region -- Constructors --

        public BaseReport()
        {
            Error += BaseReport_Error;

            Style.Font.Name = "Segoe UI";
            Style.Font.Size = Unit.Point(8.25D);
        }
        #endregion

        #region -- Properties --
        public object Attributes { get; set; }
        #endregion

        #region -- Methods --
        // Export To CSV
        public virtual void ExportToCsv(string filePath)
        {

        }

        public virtual object GetDataSource()
        {
            return DataSource;
        }

        public static bool HasData(object dataSource)
        {
            if (dataSource == null)
                return false;

            // Bound later by the engine. Do not enumerate — MoveNext can consume IQueryable
            // and ObjectDataSource is not a row collection.
            if (dataSource is IDataSource)
                return true;

            if (dataSource is string)
                return true;

            if (dataSource is DataTable table)
                return table.Rows.Count > 0;

            if (dataSource is ICollection collection)
                return collection.Count > 0;

            // Do not call MoveNext on a live IEnumerable/IQueryable.
            return true;
        }

        public static bool HasData(Report report)
        {
            if (report == null)
                return false;

            if (report.DataSource != null)
                return HasData(report.DataSource);

            // NeedDataSource reports still have a null DataSource at Page_Load.
            return false;
        }

        /// <summary>
        /// Keeps the original report (and ReportParameters) when there is no data.
        /// Does not change DataSource type. Page header + SkipBlankPages ensures a page
        /// so Telerik does not fail with a missing report definition.
        /// </summary>
        public static void EnsureReportHasContent(Report report)
        {
            if (report == null)
                return;

            // NeedDataSource: DataSource is filled in NeedDataSource, not at Page_Load.
            // Do not walk Items / Find — Telerik Find(null/empty) throws Parameter name: key.
            if (report.DataSource == null)
                return;

            if (HasData(report.DataSource) || HasNestedBoundDataSource(report))
            {
                SetNoDataMessageVisible(report, false);
                return;
            }

            report.SkipBlankPages = false;
            foreach (var group in report.Groups)
                group.GroupKeepTogether = GroupKeepTogether.None;

            SetTableNoDataMessages(report);
            AddNoDataTextBox(report);
            SetNoDataMessageVisible(report, true);
        }

        public static bool IsEmptyReportException(Exception exception)
        {
            while (exception != null)
            {
                if (!string.IsNullOrEmpty(exception.Message) &&
                    exception.Message.IndexOf("did not produce any significant content",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;

                exception = exception.InnerException;
            }

            return false;
        }

        /// <summary>
        /// True when a nested DataItem already has a bound source (IDataSource or rows).
        /// Only walks report sections / direct children — not table cell trees.
        /// </summary>
        private static bool HasNestedBoundDataSource(Report report)
        {
            if (report?.Items == null)
                return false;

            foreach (ReportItemBase section in report.Items)
            {
                if (section is DataItem sectionData && sectionData.DataSource != null)
                    return true;

                if (section?.Items == null)
                    continue;

                foreach (ReportItemBase child in section.Items)
                {
                    if (child is DataItem dataItem && dataItem.DataSource != null)
                        return true;
                }
            }

            return false;
        }

        private static void SetTableNoDataMessages(Report report)
        {
            if (report?.Items == null)
                return;

            foreach (ReportItemBase section in report.Items)
            {
                if (section is Table sectionTable)
                    sectionTable.NoDataMessage = DataNotAvailableMessage;

                if (section?.Items == null)
                    continue;

                foreach (ReportItemBase child in section.Items)
                {
                    if (child is Table table)
                        table.NoDataMessage = DataNotAvailableMessage;
                }
            }
        }

        private static TextBox FindNoDataTextBox(Report report)
        {
            if (report?.Items == null)
                return null;

            foreach (ReportItemBase section in report.Items)
            {
                if (section is TextBox sectionBox &&
                    string.Equals(sectionBox.Name, "txtNoDataMessage", StringComparison.Ordinal))
                    return sectionBox;

                if (section?.Items == null)
                    continue;

                foreach (ReportItemBase child in section.Items)
                {
                    if (child is TextBox textBox &&
                        string.Equals(textBox.Name, "txtNoDataMessage", StringComparison.Ordinal))
                        return textBox;
                }
            }

            return null;
        }

        private static void AddNoDataTextBox(Report report)
        {
            if (FindNoDataTextBox(report) != null)
                return;

            var textBox = new TextBox
            {
                Name = "txtNoDataMessage",
                Value = DataNotAvailableMessage,
                Size = new SizeU(Unit.Inch(7.5), Unit.Inch(0.6)),
                Location = new PointU(Unit.Inch(0.25), Unit.Inch(0.1))
            };
            textBox.Style.Font.Size = Unit.Point(14);
            textBox.Style.Font.Bold = true;
            textBox.Style.TextAlign = HorizontalAlign.Center;
            textBox.Style.VerticalAlign = VerticalAlign.Middle;

            var pageHeader = report.Items.OfType<PageHeaderSection>().FirstOrDefault();
            if (pageHeader == null)
            {
                pageHeader = new PageHeaderSection
                {
                    Height = Unit.Inch(0.8),
                    Name = "pageHeaderNoData"
                };
                report.Items.Add(pageHeader);
            }
            else if (pageHeader.Height.Value < 0.8)
            {
                pageHeader.Height = Unit.Inch(0.8);
            }

            pageHeader.Items.Add(textBox);
        }

        private static void SetNoDataMessageVisible(Report report, bool visible)
        {
            var textBox = FindNoDataTextBox(report);
            if (textBox != null)
                textBox.Visible = visible;
        }

        #endregion

        #region -- Events --
        public virtual void OnActionExecuting(object sender, InteractiveActionCancelEventArgs args)
        {

        }

        private void BaseReport_Error(object sender, ErrorEventArgs eventArgs)
        {
            LogHandler.LogInfo(eventArgs.Exception);
            LogHandler.LogError(eventArgs.Exception);
        }
        #endregion
    }
}
