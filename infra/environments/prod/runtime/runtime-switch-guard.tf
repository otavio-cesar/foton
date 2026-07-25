locals {
  runtime_state_bucket = "foton-ev-prod-us-tfstate-045444243386"
  runtime_state_key    = "foton-ev/prod/us-runtime/terraform.tfstate"
  runtime_state_region = "us-east-1"
}

data "terraform_remote_state" "runtime_guard" {
  backend = "s3"

  config = {
    bucket       = local.runtime_state_bucket
    key          = local.runtime_state_key
    region       = local.runtime_state_region
    encrypt      = true
    use_lockfile = true
  }
}

locals {
  state_runtime_kind = try(
    data.terraform_remote_state.runtime_guard.outputs.runtime_kind,
    null
  )
}
