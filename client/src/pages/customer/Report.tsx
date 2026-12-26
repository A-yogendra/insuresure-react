import { useQuery } from "@tanstack/react-query";
import { useParams } from "react-router-dom";
import { ReadinessReportView } from "../../components/Domain";
import { ErrorAlert, PageHeader, Spinner } from "../../components/ui";
import { api } from "../../lib/api";
import type { ReadinessReport } from "../../lib/types";

export default function Report() {
  const { id } = useParams();
  const { data, error, isLoading } = useQuery({ queryKey: ["report", id], queryFn: () => api.get<ReadinessReport>(`/claims/${id}/report`) });
  if (isLoading) return <Spinner />;
  if (!data) return <ErrorAlert error={error} />;
  return (
    <>
      <PageHeader back={{ to: `/app/claims/${id}`, label: data.claimNumber }} title="Claim readiness report" subtitle={`${data.memberName} · ${data.diagnosis}`} />
      <ReadinessReportView report={data} pdfPath={`/claims/${id}/report.pdf`} />
    </>
  );
}
