using System.Collections.Generic;
using System.Threading.Tasks;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UDCG.Application.Feature.Roles.Interfaces;
using UDCG.Application.Feature.Roles.Resources;

namespace UCDGAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RoleController : ControllerBase
    {
        private readonly IRoleRepository _roleRepository;
        private readonly IMapper _mapper;

        public RoleController(IRoleRepository roleRepository, IMapper mapper)
        {
            _roleRepository = roleRepository;
            _mapper         = mapper;
        }

        [AllowAnonymous]
        [HttpGet("/api/roles")]
        public async Task<IActionResult> GetRoles()
        {
            var results = await _roleRepository.GetRoles();
            var readRolesResource = _mapper.Map<List<ReadRoleResource>>(results);
            return Ok(readRolesResource);
        }

        [AllowAnonymous]
        [HttpGet("/api/roles/AssignableUserRoles")]
        public async Task<IActionResult> GetAssignableUserRoles()
        {
            var results = await _roleRepository.GetAssignableUserRoles();
            var readRolesResource = _mapper.Map<List<ReadRoleResource>>(results);
            return Ok(readRolesResource);
        }

        [AllowAnonymous]
        [HttpGet("/api/roles/TempAssignableUserRoles")]
        public async Task<IActionResult> GetTempAssignableUserRoles()
        {
            var results = await _roleRepository.GetTempAssignableUserRoles();
            var readRolesResource = _mapper.Map<List<ReadRoleResource>>(results);
            return Ok(readRolesResource);
        }

        [AllowAnonymous]
        [HttpGet("/api/roles/CurrentTempUserRole/{username}")]
        public async Task<IActionResult> GetCurrentTempUserRole(string username)
        {
            var results = await _roleRepository.GetCurrentTempUserRole(username);
            var readRolesResource = _mapper.Map<ReadRoleResource>(results);
            return Ok(readRolesResource);
        }
    }
}
