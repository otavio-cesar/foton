output "runtime_kind" {
  description = "Architecture currently represented by this runtime state."
  value       = var.runtime_kind

  precondition {
    condition = (
      local.state_runtime_kind == null ||
      local.state_runtime_kind == var.runtime_kind
    )
    error_message = "Direct runtime replacement is blocked: destroy the current runtime, confirm an empty state, run terraform init again, and only then select the other runtime_kind."
  }
}

output "api_origin" {
  description = "Normalized origin contract copied into the foundation after runtime validation."
  value = (
    var.runtime_kind == "ecs"
    ? module.ecs["active"].api_origin
    : module.lambda["active"].api_origin
  )
}

output "validation_endpoint" {
  description = "Direct endpoint for signed or infrastructure-level validation before edge activation."
  value = (
    var.runtime_kind == "ecs"
    ? module.ecs["active"].load_balancer_url
    : module.lambda["active"].function_url
  )
}

output "data_bucket" {
  description = "Disposable data bucket owned by the selected runtime."
  value = (
    var.runtime_kind == "ecs"
    ? module.ecs["active"].snapshot_bucket
    : module.lambda["active"].quotes_bucket
  )
}
